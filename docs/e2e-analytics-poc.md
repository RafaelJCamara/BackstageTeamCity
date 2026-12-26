# TeamCity E2E Analytics POC

This guide records the agreed design, local setup, implementation choices, validation, and current limits of this proof of concept.

## Goal and data flow

Collect completed end-to-end test builds from TeamCity, retain build and test-occurrence history in SQL Server, expose analytics through a .NET API, and view them in a dedicated Backstage page.

```text
GitHub sample repo → TeamCity → .NET 10 Collector → SQL Server
                                      ↓
Backstage ← Analytics API (.NET 10) ← SQL Server
   └── PostgreSQL for Backstage's own state
```

The sample project is a separate public repository and Git submodule: [RafaelJCamara/teamcity-e2e-demo](https://github.com/RafaelJCamara/teamcity-e2e-demo). It targets .NET 8 so the TeamCity agent exercises the requested .NET 8 test workflow. The collector, API, and Persistence projects target .NET 10. NuGet versions are centralized in `Directory.Packages.props`; EF Core packages are all 10.0.15.

## Repository map

| Path | Responsibility |
| --- | --- |
| `src/E2EAnalytics.Domain` | `TestBuild` and `TestExecution` entities |
| `src/E2EAnalytics.Persistence` | Shared EF Core DbContext, SQL Server configuration, design-time factory, and migrations |
| `src/E2EAnalytics.Collector` | TeamCity REST client and polling `BackgroundService` |
| `src/E2EAnalytics.Api` | Analytics and health endpoints |
| `tests/E2EAnalytics.Tests` | Collector mapping, persistence model, and calculation tests |
| `backstage/packages/app/src/modules/teamcity-stats` | `/e2e-analytics` page, summary cards, tables, and trend chart |
| `backstage/plugins/teamcity-stats-backend` | Backstage API routes that proxy to the Analytics API |
| `teamcity/bootstrap-e2e-demo.ps1` | Idempotent TeamCity sample-project setup and validation-build queueing |
| `teamcity/agent` | Pinned TeamCity agent image with .NET 8 SDK |
| `teamcity-e2e-demo` | Local checkout of the public sample repository for the agent mount |
| `scripts/seed-fake-history.sql` | Adds synthetic seven-day trend data |
| `scripts/remove-fake-history.sql` | Removes only the synthetic history rows |

## Services and local URLs

`docker-compose.yml` runs these services with pinned images and named persistent volumes:

| Service | Local endpoint | Role |
| --- | --- | --- |
| TeamCity server | `http://localhost:8111` | Build configuration, VCS trigger, test occurrence UI |
| TeamCity agent | internal | Builds the .NET 8 sample project |
| SQL Server 2022 | `localhost:1433` | Analytics data only |
| PostgreSQL 17 | `localhost:5432` | Backstage database only |
| Analytics API | `http://localhost:8080` | Read-only analytics HTTP API |
| Backstage | `http://localhost:7007` | Dashboard and Guest sign-in |

Inside Compose, services use their Compose DNS names (`teamcity`, `sqlserver`, `postgres`, and `e2e-analytics-api`). SQL Server migrations are applied by the Collector when it starts; the API and Collector share the same Persistence project and DbContext. The Collector retries database startup and polls TeamCity every 300 seconds by default.

## Configuration and startup

The sample repo is a Git submodule. On a fresh clone, fetch it before starting the agent container:

```powershell
git submodule update --init --recursive
```

The root `.env` is local-only and ignored by Git. Do not commit it. `.env.example` lists the settings:

| Variable | Purpose |
| --- | --- |
| `TEAMCITY_TOKEN` | TeamCity REST personal access token used by the setup script and Collector |
| `TEAMCITY_URL` | Host URL for the setup script, normally `http://localhost:8111` |
| `TEAMCITY_BASE_URL` | TeamCity URL from inside Compose, normally `http://teamcity:8111` |
| `TEAMCITY_BUILD_CONFIGURATION_ID` | Collector's configured TeamCity build configuration ID |
| `TEAMCITY_POLLING_INTERVAL_SECONDS` | Collector polling interval; default is 300 seconds |
| `SQL_SA_PASSWORD` | Local SQL Server `sa` password |
| `POSTGRES_USER`, `POSTGRES_PASSWORD` | Local Backstage PostgreSQL credentials |

Use a TeamCity token with permission to read build details and test occurrences. Run:

```powershell
docker compose up -d --build
docker compose ps
```

On a new TeamCity volume, finish TeamCity's first-run setup in the browser. Authorize the `backstage-dotnet-e2e` agent under **Agents → Unauthorized** if it is waiting for approval. Then provision the sample project and queue one passing and one failing build:

```powershell
./teamcity/bootstrap-e2e-demo.ps1 -QueueValidationBuilds
```

The script creates project **E2E Demo** and build configuration **E2E Demo - Automated Tests** (`E2E_Demo_Automated_Tests`), attaches the public GitHub repository, sets the three `dotnet restore`, `dotnet build`, and `dotnet test` steps, enables a VCS trigger, and publishes `TestResults/**/*.trx` as artifacts. It configures MSTest/TRX XML report processing with `+:TestResults/**/*.trx` and explicitly imports the TRX test results, so TeamCity's Tests tab and REST API contain individual occurrences. The test step retains the test process exit code so a test failure fails the build after importing the report.

`env.DEMO_FAIL_TEST` defaults to `false`. The script queues two builds with explicit overrides: `false`, then `true`. Pushes to the public GitHub repo also trigger a build.

Open [http://localhost:7007/e2e-analytics](http://localhost:7007/e2e-analytics) and sign in as **Guest**. The Backstage frontend calls `/api/e2e-analytics/*`; its backend plugin proxies those requests to `e2e-analytics-api`. The API URL is set in Compose config, not hardcoded in the page.

To stop services while retaining data:

```powershell
docker compose down
```

`docker compose down -v` removes named volumes and permanently deletes local TeamCity and database state. Persistent volumes also retain the credentials initialized on first database creation; changing a password in `.env` alone does not rewrite an existing SQL Server or PostgreSQL role password.

## Data model and collection

`TestBuild` stores the TeamCity build ID, build configuration ID, number, status, start/finish time, URL, and total/passed/failed/ignored/muted counts. `TeamCityBuildId` is the non-generated primary key, so it matches TeamCity's actual build ID.

`TestExecution` stores a string TeamCity test-occurrence ID, build ID, test name, status, and duration in milliseconds. A unique index on `(TeamCityBuildId, TeamCityTestOccurrenceId)` makes polling idempotent. The schema also indexes finish date, configuration ID, build status/date, and test status/build ID.

The Collector requests finished builds, uses finish date with a 15-minute overlap, follows `nextHref` on build and test-occurrence requests, and persists each build and its test occurrences in a database transaction. It updates existing records on repeat polls. TeamCity REST calls use retries with exponential backoff. The token is read from `TEAMCITY_TOKEN` and is not stored in source-controlled app settings.

## Analytics API

| Route | Result |
| --- | --- |
| `GET /api/analytics/summary?hours=24` | Build totals/status and test totals/pass rate for the time window |
| `GET /api/analytics/pipelines?hours=168` | Build totals and test metrics by TeamCity build configuration |
| `GET /api/analytics/timeseries?hours=168` | Historical hourly buckets for up to 48 hours; daily buckets for longer periods |
| `GET /api/analytics/failures?hours=168` | Frequently failing test occurrences with the corresponding build link |
| `GET /api/analytics/builds?hours=168` | Recent builds and test counts |
| `GET /health` | API health |

Test pass rate is `passed / (passed + failed) * 100`; ignored tests are excluded from the denominator. Build success rate is a separate summary field.

## Backstage dashboard

The sidebar has an **E2E Analytics** item and the page route is `/e2e-analytics`. The page shows summary cards for builds, executions, passed/failed tests, and pass rate; a seven-day trend; pipeline metrics; recent builds; and failed-test rows linked to TeamCity.

The chart's date labels use Backstage's theme secondary text color so they remain readable in dark and light modes. The chart shows only timestamps returned by the timeseries endpoint; it does not fill empty intervals with zero-valued points.

## Sample app and expected validation

The sample is a small Calculator library with Add, Subtract, Multiply, and Divide behavior. Its six xUnit tests include `DemoFailure_ShouldFailWhenEnabled`, controlled by `DEMO_FAIL_TEST`.

```powershell
$env:DEMO_FAIL_TEST = 'false'
dotnet test teamcity-e2e-demo/TeamCityE2EDemo.sln --logger 'trx;LogFileName=e2e-tests.trx' --results-directory teamcity-e2e-demo/TestResults

$env:DEMO_FAIL_TEST = 'true'
dotnet test teamcity-e2e-demo/TeamCityE2EDemo.sln --logger 'trx;LogFileName=e2e-tests.trx' --results-directory teamcity-e2e-demo/TestResults
```

The final TeamCity validation pair was build **#5** (build ID 105) and build **#6** (build ID 106):

| Run | Build status | Total | Passed | Failed | Pass rate |
| --- | --- | ---: | ---: | ---: | ---: |
| `DEMO_FAIL_TEST=false` | SUCCESS | 6 | 6 | 0 | 100% |
| `DEMO_FAIL_TEST=true` | FAILURE | 6 | 5 | 1 | 83.33% |
| Both runs combined | — | 12 | 11 | 1 | 91.67% |

TeamCity REST showed six test occurrences for each final build. The failing occurrence maps to `DemoFailure_ShouldFailWhenEnabled`. The .NET solution test suite passed 3/3 tests, the Analytics API and database were checked, and the Backstage route was checked after startup.

## Synthetic seven-day trend data

The repository includes six clearly labeled synthetic builds, `SYNTHETIC_HISTORY`, with six test occurrences each. Their timestamps are 1.5 through 6.5 days old, leaving the actual TeamCity runs as the current-day data points. These rows are intended only to make the trend chart visibly useful in a local POC; they are not TeamCity data.

Seed/reseed from PowerShell:

```powershell
$sqlContainer = (docker compose ps -q sqlserver).Trim()
docker cp scripts/seed-fake-history.sql "${sqlContainer}:/tmp/seed-fake-history.sql"
docker compose exec -T sqlserver sh -lc '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d E2EAnalytics -i /tmp/seed-fake-history.sql'
```

Remove only synthetic rows:

```powershell
$sqlContainer = (docker compose ps -q sqlserver).Trim()
docker cp scripts/remove-fake-history.sql "${sqlContainer}:/tmp/remove-fake-history.sql"
docker compose exec -T sqlserver sh -lc '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d E2EAnalytics -i /tmp/remove-fake-history.sql'
```

Refresh Backstage after seeding or deleting. The seed script replaces its own `SYNTHETIC_HISTORY` rows and is safe to rerun.

## Verification and useful commands

```powershell
dotnet test E2EAnalytics.slnx
docker compose ps
docker compose logs -f collector
Invoke-RestMethod 'http://localhost:8080/api/analytics/summary?hours=24'
Invoke-RestMethod 'http://localhost:8080/api/analytics/timeseries?hours=168'
```

The Collector/API test suite currently contains three tests. It covers summary pass-rate calculation, the unique occurrence index, and TeamCity pagination/string occurrence IDs.

## Current limits and operational notes

- Only the sample TeamCity configuration ID is wired into Compose (`TEAMCITY_BUILD_CONFIGURATION_ID`). To collect more configurations, add `TeamCity__BuildConfigurationIds__1`, `__2`, and so on to the Collector service environment, or extend Compose to map a comma-separated list. The intended real pipeline IDs have not been supplied in this POC.
- Builds **#1–#4** were setup attempts made before TRX reporting was corrected. They remain in TeamCity history. Because the Collector deliberately re-polls a 15-minute overlap, those builds can reappear in SQL/API results while they are inside that overlap. Builds #5/#6 are the validated runs. To keep only the final pair in a brand-new analytics DB, initialize SQL Server after the sample TeamCity setup runs are no longer in the Collector lookback window, or remove the old TeamCity builds through TeamCity's own cleanup controls.
- A fresh TeamCity server needs its browser-based first-run setup and agent authorization. The bootstrap script does not bypass those security setup steps.
- Backstage uses Guest auth for local development. Replace it with the organization's normal auth provider before exposing this POC beyond local development.
- Database passwords and TeamCity tokens must remain in the local ignored `.env` or another secret store. The Compose configuration is for development, not a production deployment.

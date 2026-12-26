# E2E Analytics POC

Local proof of concept for collecting TeamCity test results, storing them in SQL Server, exposing analytics through a .NET 10 API, and displaying them in Backstage.

Start here: [E2E Analytics setup, design, and operations guide](docs/e2e-analytics-poc.md).

## Quick start

1. Fetch the separate sample repository submodule:

   ```powershell
   git submodule update --init --recursive
   ```

2. Fill in the ignored root `.env` using [.env.example](.env.example). Set a TeamCity REST token and distinct local SQL Server and PostgreSQL passwords.
3. Start the services:

   ```powershell
   docker compose up -d --build
   ```

4. Complete TeamCity's first-run setup and authorize the `backstage-dotnet-e2e` agent if TeamCity lists it as unauthorized.
5. Configure the sample project and queue the passing and failing validation builds:

   ```powershell
   ./teamcity/bootstrap-e2e-demo.ps1 -QueueValidationBuilds
   ```

6. Open [http://localhost:7007/e2e-analytics](http://localhost:7007/e2e-analytics) and sign in as Guest.

The full guide documents the services, TeamCity setup, API, dashboard, synthetic trend data, validation, and troubleshooting.

## Local checks

```powershell
dotnet test E2EAnalytics.slnx
docker compose ps
docker compose logs -f collector
```

The sample test repository is [teamcity-e2e-demo](https://github.com/RafaelJCamara/teamcity-e2e-demo). The collector is currently configured for its TeamCity build configuration; see the guide to add more configuration IDs.

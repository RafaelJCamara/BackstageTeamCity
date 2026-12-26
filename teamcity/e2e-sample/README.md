# Sample .NET E2E test app

This sample is an ASP.NET Core service with HTTP-level integration tests using `WebApplicationFactory`. The TeamCity agent runs `dotnet test` against this folder. The tests boot the app in-process and exercise its public HTTP endpoints.

The sources are mounted into the local TeamCity agent at `/workspace/e2e-sample` by the repository Docker Compose setup. In TeamCity, configure a Command Line step to run:

```sh
bash /workspace/e2e-sample/run-in-teamcity.sh
```

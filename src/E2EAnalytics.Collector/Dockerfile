FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Packages.props ./
COPY src/E2EAnalytics.Domain/E2EAnalytics.Domain.csproj src/E2EAnalytics.Domain/
COPY src/E2EAnalytics.Persistence/E2EAnalytics.Persistence.csproj src/E2EAnalytics.Persistence/
COPY src/E2EAnalytics.Collector/E2EAnalytics.Collector.csproj src/E2EAnalytics.Collector/
RUN dotnet restore src/E2EAnalytics.Collector/E2EAnalytics.Collector.csproj
COPY src/E2EAnalytics.Domain/ src/E2EAnalytics.Domain/
COPY src/E2EAnalytics.Persistence/ src/E2EAnalytics.Persistence/
COPY src/E2EAnalytics.Collector/ src/E2EAnalytics.Collector/
RUN dotnet publish src/E2EAnalytics.Collector/E2EAnalytics.Collector.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /out ./
ENTRYPOINT ["dotnet", "E2EAnalytics.Collector.dll"]

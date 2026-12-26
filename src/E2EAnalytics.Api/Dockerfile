FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Packages.props ./
COPY src/E2EAnalytics.Domain/E2EAnalytics.Domain.csproj src/E2EAnalytics.Domain/
COPY src/E2EAnalytics.Persistence/E2EAnalytics.Persistence.csproj src/E2EAnalytics.Persistence/
COPY src/E2EAnalytics.Api/E2EAnalytics.Api.csproj src/E2EAnalytics.Api/
RUN dotnet restore src/E2EAnalytics.Api/E2EAnalytics.Api.csproj
COPY src/E2EAnalytics.Domain/ src/E2EAnalytics.Domain/
COPY src/E2EAnalytics.Persistence/ src/E2EAnalytics.Persistence/
COPY src/E2EAnalytics.Api/ src/E2EAnalytics.Api/
RUN dotnet publish src/E2EAnalytics.Api/E2EAnalytics.Api.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /out ./
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
HEALTHCHECK --interval=15s --timeout=3s --retries=10 CMD curl -fsS http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "E2EAnalytics.Api.dll"]

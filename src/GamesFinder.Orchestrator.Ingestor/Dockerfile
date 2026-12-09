# Ingestor worker image, used by both compose files (no hot reload: rebuild the image after a change).
# Build context: the repository root.

# 1. Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app

# Only the projects the Ingestor references, so a change elsewhere does not invalidate the restore layer
COPY src/GamesFinder.Orchestrator.Domain/*.csproj ./src/GamesFinder.Orchestrator.Domain/
COPY src/GamesFinder.Orchestrator.Publisher/*.csproj ./src/GamesFinder.Orchestrator.Publisher/
COPY src/GamesFinder.Orchestrator.Ingestor/*.csproj ./src/GamesFinder.Orchestrator.Ingestor/
RUN dotnet restore src/GamesFinder.Orchestrator.Ingestor/GamesFinder.Orchestrator.Ingestor.csproj

COPY src/GamesFinder.Orchestrator.Domain/ ./src/GamesFinder.Orchestrator.Domain/
COPY src/GamesFinder.Orchestrator.Publisher/ ./src/GamesFinder.Orchestrator.Publisher/
COPY src/GamesFinder.Orchestrator.Ingestor/ ./src/GamesFinder.Orchestrator.Ingestor/
RUN dotnet publish src/GamesFinder.Orchestrator.Ingestor/GamesFinder.Orchestrator.Ingestor.csproj \
  -c Release -o /app/publish --no-restore /p:UseAppHost=false

# 2. Runtime
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID

ENTRYPOINT ["dotnet", "GamesFinder.Orchestrator.Ingestor.dll"]

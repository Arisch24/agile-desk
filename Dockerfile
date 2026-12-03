# 1. Frontend: uses the committed openapi types, no dotnet needed.
FROM node:22-slim AS web
WORKDIR /src
RUN corepack enable
COPY pnpm-lock.yaml pnpm-workspace.yaml package.json ./
COPY frontend/package.json frontend/
RUN pnpm install --frozen-lockfile --ignore-scripts
COPY frontend frontend
RUN pnpm -C frontend build

# 2. Backend: publish with the built SPA in wwwroot.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src
COPY backend/AgileDesk.Api backend/AgileDesk.Api
COPY --from=web /src/backend/AgileDesk.Api/wwwroot backend/AgileDesk.Api/wwwroot
# The spec is already committed; skip build-time generation (needs no app startup).
RUN dotnet publish backend/AgileDesk.Api -c Release -o /out -p:OpenApiGenerateDocuments=false

# 3. Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /out .
EXPOSE 8080
ENTRYPOINT ["dotnet", "AgileDesk.Api.dll"]

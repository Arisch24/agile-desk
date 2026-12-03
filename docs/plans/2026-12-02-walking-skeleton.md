# Plan: Walking skeleton (#1)

Goal: prove the whole pipeline end to end with zero features. Page shows "API healthy" (incl. DB reachable), via generated TS types, in dev and in a single prod Docker image, green in CI.

Out of scope (later tickets): Identity/auth (#3), EF migrations on deploy (#2), Tailwind + shadcn/ui (#3, first real UI), SignalR (#10), any LLM call (#8).

## Layout

```
backend/
  AgileDesk.slnx
  AgileDesk.Api/          # webapi, Minimal APIs
  AgileDesk.Api.Tests/    # xUnit + WebApplicationFactory + Testcontainers
frontend/                 # Vite react-ts, pnpm workspace member
openapi/AgileDesk.Api.json  # generated at backend build, committed
docker-compose.yml
Dockerfile
.github/workflows/ci.yml
pnpm-workspace.yaml       # packages: [frontend]  (keeps one lockfile at root)
.env.example
README.md
```

## Steps

### 1. Backend

- `dotnet new webapi` (Minimal APIs, no controllers), `dotnet new sln --format slnx`, test project from the default `xunit` template.
- Fixed dev port in `launchSettings.json` (e.g. `http://localhost:5080`) so the Vite proxy has a stable target.
- EF Core + Npgsql: empty `AppDbContext` (no entities yet; #3 adds Identity tables). Connection string `ConnectionStrings:Default`; dev value in `appsettings.Development.json` matches compose defaults (local-only creds, not secrets).
- Health: `AddHealthChecks().AddDbContextCheck<AppDbContext>()`. Expose **one** typed endpoint `GET /api/health` → `HealthResponse(string Status, bool Database)` that calls `HealthCheckService`. Typed so it lands in OpenAPI; Render (#2) points at the same URL.
- No DB access at startup: build-time OpenAPI generation runs the app's entry point.
- OpenAPI: `AddOpenApi()` + `MapOpenApi()` (dev only), plus `Microsoft.Extensions.ApiDescription.Server` with `OpenApiDocumentsDirectory` → `../../openapi`, so every build writes `openapi/AgileDesk.Api.json`.
- SPA hosting (prod): `UseDefaultFiles()` + `UseStaticFiles()` + `MapFallbackToFile("index.html")`.
  - **Edge case:** the fallback must not swallow unknown API routes. Add a fallback on the `/api` group returning 404, so `/api/nope` → 404 JSON, not `index.html` with 200.

### 2. Frontend

- `pnpm create vite frontend --template react-ts`; add `frontend` to `pnpm-workspace.yaml`.
- `vite.config.ts`:
  - `server.proxy`: `/api` and `/hubs` (ws: true) → `http://localhost:5080`.
  - `build.outDir: ../backend/AgileDesk.Api/wwwroot`, `emptyOutDir: true` (already gitignored).
- Types: `openapi-typescript` generates `src/api/schema.d.ts` from `../openapi/AgileDesk.Api.json` (script `gen:api`, committed output). Client: `openapi-fetch` (typed, tiny). Data: TanStack Query.
- `App.tsx`: query `/api/health`, render "API healthy · DB ok" / error state.
- Vitest + Testing Library: one test, mocked fetch → renders healthy state.

### 3. Local infra

- `docker-compose.yml`:
  - `db`: `pgvector/pgvector` (current Postgres major), named volume, healthcheck, creds from env with defaults.
  - `ollama`: `ollama/ollama`, named volume, under `profiles: [ai]` so the default `docker compose up` doesn't pull a multi-GB image until #8 needs it.
- `.env.example`: DB creds, `ConnectionStrings__Default`.

### 4. Prod image

Multi-stage `Dockerfile` at repo root:

1. `node` stage: corepack pnpm, `pnpm install --frozen-lockfile`, `pnpm -C frontend build` (uses the committed schema, so no dotnet needed here).
2. `sdk:10.0` stage: copy built `wwwroot`, `dotnet publish -c Release` with OpenAPI build-time generation disabled.
3. `aspnet:10.0` runtime: listens on 8080 (image default); Render port wiring in #2.

### 5. CI (`.github/workflows/ci.yml`, on push + PR)

- **backend**: setup-dotnet 10 → `dotnet build` → `git diff --exit-code openapi/` (fail if API changed but json not committed) → `dotnet test` (Testcontainers starts Postgres; Docker is available on `ubuntu-latest`).
- **frontend**: pnpm + node → `pnpm install --frozen-lockfile` → `pnpm -C frontend gen:api` → `git diff --exit-code` (stale types) → `lint` → `test` → `build`.
- **image**: `docker build .` (verifies the prod image only; no push).

### 6. Tests

- Backend (WebApplicationFactory + Testcontainers Postgres):
  - `GET /api/health` → 200, `Database: true`.
  - `GET /api/does-not-exist` → 404, not `index.html`.
- Frontend: health state renders from mocked response.

### 7. Docs

- README: prerequisites (.NET 10 SDK, Node 22 + pnpm, Docker), the 3 dev commands (`docker compose up -d`, `dotnet watch --project backend/AgileDesk.Api`, `pnpm -C frontend dev`), how to regenerate types, how to build the image.
- `AGENTS.md`: replace "No application code yet" with real build/test/single-test commands (`dotnet test --filter "FullyQualifiedName~Health"`, `pnpm -C frontend test -- -t "<name>"`).

## Verification (done = all true)

1. `docker compose up -d` + API + `pnpm -C frontend dev` → `localhost:5173` shows "API healthy · DB ok".
2. Stop the db container → page shows unhealthy/DB down (proves the check is real).
3. `docker build -t agile-desk . && docker run -p 8080:8080 -e ConnectionStrings__Default=... agile-desk` → `localhost:8080` serves the page and `/api/health` from one origin.
4. Change a response type, rebuild without committing → CI's openapi/types diff step fails.
5. CI green on the PR; PR closes #1.

## Risks / open points

- Build-time OpenAPI generation runs `Program.cs`; any startup side effect (DB, external call) breaks the build. Keep startup pure.
- Testcontainers makes backend tests need Docker locally too (fine: compose already requires it).
- No concurrent "one command dev" script (would add a dependency); three terminals for now.

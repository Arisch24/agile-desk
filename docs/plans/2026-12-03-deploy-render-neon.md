# Plan: Deploy the skeleton to Render + Neon (#2)

Goal: public URL serving the existing image; every green push to `main` redeploys; EF migrations apply against Neon on startup. No app features.

## Steps

### 1. Migrations mechanism (code)

- Add `Microsoft.EntityFrameworkCore.Design` + `dotnet-ef` as a local tool (`.config/dotnet-tools.json`).
- `dotnet ef migrations add Initial` on the still-empty `AppDbContext`: proves the pipeline (creates `__EFMigrationsHistory`); #3 adds real tables.
- Migrate on startup **only when `Database:MigrateOnStartup=true`**, inside a hosted service (not top-level `Program.cs`).
  - Why the flag: build-time OpenAPI generation runs `Program.cs`, and CI's `dotnet build` has no DB. Default false = build stays side-effect free.
  - Set true in: Render env, test `ApiFactory`, `launchSettings.json` env (applies to `dotnet run/watch` only, not build).
  - `// shortcut: migrate-on-startup assumes one instance; move to a pre-deploy migration bundle if we ever scale out.`
- Tests: `ApiFactory` sets the flag; existing health test now also proves migrations run against Testcontainers Postgres.

### 2. Neon

- Create project; region close to the Render region (latency per query).
- Use the **direct** (non-pooler) connection string: one app instance doesn't need PgBouncer, and EF migrations dislike transaction pooling.
- Convert Neon's `postgres://` URL to Npgsql key=value form: `Host=…;Database=…;Username=…;Password=…;SSL Mode=Require;Timeout=15` (`Timeout` covers Neon cold start after auto-suspend).

### 3. Render

- Commit `render.yaml` (Blueprint) so the service config is versioned:
  - web service, `runtime: docker`, root `Dockerfile`, free plan, branch `main`.
  - auto-deploy only after CI checks pass (Render's "after CI checks pass" trigger) so a red `main` never ships.
  - `healthCheckPath: /api/health`.
  - env: `PORT=8080` (match image), `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (Render terminates TLS; needed for correct scheme → Secure cookies in #3), `Database__MigrateOnStartup=true`, `ConnectionStrings__Default` with `sync: false` (value entered in dashboard, never committed).
- Health endpoint keeps returning 200 with `Database:false` when the DB is down. Deliberate: Neon waking from suspend must not make Render restart the app.

### 4. Docs

- README: live URL, deploy model (push to `main` → CI → Render), how to set env vars.
- `.env.example`: add `Database__MigrateOnStartup`.
- `AGENTS.md`: migration commands (`dotnet ef migrations add <Name> --project backend/AgileDesk.Api`), the flag.

## Verification

1. `dotnet build` with no DB running still succeeds (CI backend job proves this).
2. Push to `main` → CI green → Render deploys → public URL shows "API healthy · DB ok".
3. Neon shows `__EFMigrationsHistory` with `Initial`.
4. Push a red commit on a branch → nothing deploys; merge only after green.
5. After ~15 min idle, first visit wakes service + DB and still shows healthy (slow first load is expected on free tiers).

## Risks / open points

- Render free web services sleep when idle → cold start of tens of seconds; acceptable for a demo, mention on README.
- Free-tier limits (Render hours, Neon compute) not verified; check dashboards after a week.
- Render's `PORT` handling and "after CI checks pass" setting name: confirm in current Render docs while writing `render.yaml`.
- Gemini key arrives with #8 as another `sync: false` env var.

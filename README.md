# Agile Desk

An AI-assisted support help desk: Customers raise Tickets, Agents work them, and AI triages each new Ticket. Portfolio project. See `CONTEXT.md` for the domain language.

.NET 10 Minimal API + PostgreSQL (pgvector) backend, Vite + React + TypeScript frontend, shipped as one Docker image.

## Prerequisites

.NET 10 SDK, Node 22 + pnpm, Docker.

## Develop

Three terminals:

```sh
docker compose up -d                       # Postgres (add --profile ai for Ollama)
dotnet watch --project backend/AgileDesk.Api   # API on :5080
pnpm -C frontend dev                       # UI on :5173
```

The login page lists public demo accounts for each Role (Customer, Agent, Admin) with one-click sign-in; they are seeded on startup. Or sign up as a Customer. To also get your own private Admin, set secrets before starting the API:

```sh
dotnet user-secrets set "Seed:AdminEmail" you@example.com --project backend/AgileDesk.Api
dotnet user-secrets set "Seed:AdminPassword" '<8+ chars, upper, lower, digit>' --project backend/AgileDesk.Api
```

In production set `Seed__AdminEmail` / `Seed__AdminPassword` in the Render dashboard.

Open http://localhost:5173. It should show "API healthy · DB ok".

## API types

The backend writes `openapi/AgileDesk.Api.json` on every build. Regenerate the TypeScript types after changing the API, and commit both files:

```sh
dotnet build backend/AgileDesk.slnx
pnpm -C frontend gen:api
```

## Test

```sh
dotnet test backend/AgileDesk.slnx   # needs Docker (Testcontainers)
pnpm -C frontend test
```

## Production image

```sh
docker build -t agile-desk .
docker run -p 8080:8080 -e 'ConnectionStrings__Default=Host=...;Database=...;Username=...;Password=...' agile-desk
```

The API serves the built SPA and `/api/health` from one origin on port 8080.

## Deploy

Push to `main`: CI runs, and Render redeploys only if it passes (`render.yaml`). The app applies EF migrations against Neon on startup. Set `ConnectionStrings__Default` (Neon direct connection, Npgsql format with `SSL Mode=Require;Timeout=15`) in the Render dashboard.

The free tier sleeps when idle, so the first visit after a while takes tens of seconds.

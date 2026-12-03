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

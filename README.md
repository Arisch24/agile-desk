# Agile Desk

An AI-assisted customer support help desk. Customers raise Tickets, Agents work them from a shared Queue, and AI does the first pass: it triages each new Ticket and drafts replies grounded in a Knowledge Base. Portfolio project. See `CONTEXT.md` for the domain language and `docs/adr/` for scope decisions.

The public demo is not linked here on purpose, to avoid abuse of the free LLM quota. Run it locally (below) or ask the author for access.

## What it does

- **Roles:** Customer (self-signup), Agent, Admin. Admins create, promote and deactivate Agents.
- **Tickets:** Replies and Internal Notes, Status transitions, a shared Queue with optional Assignee and filters.
- **AI Triage:** a background worker classifies each Ticket (category, priority, sentiment, rationale) with up to 3 attempts. The model's output is constrained to the allowed values, and a failure never loses the Ticket.
- **Live updates:** SignalR pushes Ticket changes to open pages.
- **Knowledge Base + RAG:** Admins upload Articles, which are chunked, embedded and stored in pgvector. Agents can generate a Suggested Reply grounded in the matching Articles and see which Articles it came from. Drafts are never sent automatically.
- **Guardrails:** per-user and global daily LLM caps, rate limits on AI endpoints, untrusted text delimited as data in prompts, and shared pools for public demo accounts.

## Stack

- **Backend:** .NET 10 Minimal APIs, EF Core + Npgsql, ASP.NET Core Identity (cookie auth), SignalR.
- **Database:** PostgreSQL with pgvector (Neon in production).
- **AI:** `Microsoft.Extensions.AI` over an OpenAI-compatible endpoint (Gemini by default, Ollama optional locally). No LangChain; retrieval is a pgvector cosine query.
- **Frontend:** Vite, React, TypeScript, TanStack Query, Tailwind, shadcn/ui.
- **Delivery:** one Docker image serving API and SPA from one origin, deployed on Render, with GitHub Actions CI.
- **Tests:** xunit with Testcontainers (real Postgres) and a fake LLM, so CI needs no API key; Vitest on the frontend.

## Prerequisites

.NET 10 SDK, Node 22 + pnpm, Docker.

## Develop

Three terminals:

```sh
docker compose up -d                       # Postgres with pgvector (add --profile ai for Ollama)
dotnet watch --project backend/AgileDesk.Api   # API on :5080
pnpm -C frontend dev                       # UI on :5173
```

The login page lists public demo accounts for each Role (Customer, Agent, Admin) with one-click sign-in; they are seeded on startup. Or sign up as a Customer. To also get your own private Admin, set secrets before starting the API:

```sh
dotnet user-secrets set "Seed:AdminEmail" you@example.com --project backend/AgileDesk.Api
dotnet user-secrets set "Seed:AdminPassword" '<8+ chars, upper, lower, digit>' --project backend/AgileDesk.Api
```

Open http://localhost:5173. It should show "API healthy · DB ok".

### AI (optional)

Without a key, Tickets are saved and stay Untriaged, and Suggested Replies are unavailable. To turn AI on, put a Gemini API key in user secrets. Endpoint, chat model and embedding model are in `appsettings.json`.

```sh
dotnet user-secrets set "Llm:ApiKey" <key> --project backend/AgileDesk.Api
```

Daily call caps and per-minute limits are configurable; see the Quotas and Knowledge Base notes in `AGENTS.md`.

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

## Deploy and workflow

Pull requests go to `staging`. A release PR from `staging` to `main` deploys: CI runs, and Render redeploys only if it passes (`render.yaml`). The app applies EF migrations against Neon on startup. Set `ConnectionStrings__Default` (Neon direct connection, Npgsql format with `SSL Mode=Require;Timeout=15`), the Admin seed and `Llm__ApiKey` in the Render dashboard.

The Render region matters: Gemini rejects some regions ("User location is not supported"), so the service runs in Oregon. The free tier sleeps when idle, so the first visit after a while takes tens of seconds.

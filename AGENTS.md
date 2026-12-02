# agile-desk

## Status

When reporting information to me, be extremely concise and sacrifice grammar for sake of concision.

No application code yet. The architecture below is what was agreed for the MVP; update this file (and add build/test commands) once the scaffold exists.

## Planned architecture

AI support help desk, portfolio project. Monorepo, shipped as **one Docker image on one host**:

- `backend/` — .NET 10, ASP.NET Core Minimal APIs, single project (`AgileDesk.Api`) plus `AgileDesk.Api.Tests`. EF Core + Npgsql on PostgreSQL with pgvector (Neon in prod, `pgvector/pgvector` in Docker locally). SignalR for live ticket updates. ASP.NET Core Identity (`MapIdentityApi`, cookie auth) with roles Customer / Agent / Admin. LLM calls go through `Microsoft.Extensions.AI` (Ollama locally, free-tier hosted API in prod).
- `frontend/` — Vite + React + TypeScript, TanStack Query, Tailwind + shadcn/ui, `@microsoft/signalr`. Built into the API's `wwwroot` and served by the .NET app, so everything is same-origin (no CORS; Identity cookies just work). In dev, Vite proxies `/api` and `/hubs` to the backend.
- API types: the backend emits `openapi.json` at build time (`Microsoft.Extensions.ApiDescription.Server`); the frontend generates TS types from that file. Don't hand-write API types.

## Invariants

- AI triage runs in a background worker (`BackgroundService` + `Channel<T>`), never on the request path. If the LLM fails or times out, the ticket is still saved with triage marked pending — never lose a ticket to an AI error.
- AI endpoints are rate-limited (built-in rate limiter) with a per-user daily cap, to protect the free LLM quota on the public demo.
- Secrets: `dotnet user-secrets` locally, env vars in prod; only `.env.example` is committed.

## MVP scope

Domain vocabulary and rules live in `CONTEXT.md`; scope boundaries in `docs/adr/`.

In: Customer self-signup, Admin-managed Agents, Tickets with Replies and Internal Notes, Status transitions, shared Queue with optional Assignee, AI Triage (structured JSON constrained to the fixed values, plus Triage Rationale), live updates via SignalR.

Implementation decisions:

- AI Triage: up to 3 attempts, then the Ticket stays Untriaged for manual Triage. Customer text goes into the prompt delimited as data; reject any output outside the allowed values.
- Queue default: Open Tickets, Untriaged first, then Priority (Urgent first), then oldest first. Filters: Status, Assignee (Mine / Unassigned / All), Category.
- Demo: the login page shows only the shared demo Agent; visitors self-signup as Customers. The single Admin's credentials come from secrets, never seeded publicly. A nightly reseed job resets demo data and re-creates the Admin.

Deferred: RAG suggested replies, self-service bot, re-Triage on later Messages, Customer history as Triage context, email notifications, attachments, SLAs, multi-tenancy (ADR 0001).

## Agent skills

### Issue tracker

Issues are tracked in this repo's GitHub Issues via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: needs-triage, needs-info, ready-for-agent, ready-for-human, wontfix. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` + `docs/adr/` at the repo root. See `docs/agents/domain.md`.

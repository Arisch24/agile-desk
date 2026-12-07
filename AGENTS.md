# agile-desk

## Status

When reporting information to me, be extremely concise and sacrifice grammar for sake of concision.

Walking skeleton is in place (#1): health endpoint, generated TS types, one prod image, CI.

## Commands

Needs .NET 10 SDK, Node 22, pnpm, Docker (backend tests use Testcontainers).

- DB: `docker compose up -d` (Ollama only via `--profile ai`)
- API: `dotnet watch --project backend/AgileDesk.Api` (http://localhost:5080)
- Web: `pnpm -C frontend dev` (http://localhost:5173, proxies `/api`, `/hubs`)
- Backend tests: `dotnet test backend/AgileDesk.slnx`; one: `dotnet test backend/AgileDesk.slnx --filter "FullyQualifiedName~Health"`
- Frontend: `pnpm -C frontend test` (one: `pnpm -C frontend test -- -t "<name>"`), `pnpm -C frontend lint`, `pnpm -C frontend build`
- API types: any `dotnet build` rewrites `openapi/AgileDesk.Api.json`; then `pnpm -C frontend gen:api`. Commit both (CI fails on a stale diff).
- Prod image: `docker build -t agile-desk .`
- Migrations: `dotnet ef migrations add <Name> --project backend/AgileDesk.Api` (tool restored by `dotnet tool restore`; run with `ASPNETCORE_ENVIRONMENT=Development`). Applied on startup only when `Database__MigrateOnStartup=true` (set in launchSettings, tests, Render); off by default so `dotnet build` stays DB-free.
- Admin seed: `Seed__AdminEmail` / `Seed__AdminPassword` (`dotnet user-secrets set "Seed:AdminEmail" ... --project backend/AgileDesk.Api` in dev, Render env in prod); skipped with a warning if unset. Demo account creds (Customer/Agent/Admin) are public in `appsettings.json`.
- LLM (AI Triage): `dotnet user-secrets set "Llm:ApiKey" <key> --project backend/AgileDesk.Api` (dev), `Llm__ApiKey` in Render env (prod). A key saved by the real Admin in Settings (encrypted in `AppSettings`) overrides it; see ADR 0004. Endpoint/model in `appsettings.json` (Gemini default); no key = no Triage, Tickets stay Untriaged. Tests use a fake `IChatClient`, no key needed.
- Quotas (all in config, defaults in code): `RateLimit:TicketsPerMinute` (5, per IP, shared by raise-Ticket and Customer Messages), `Limits:TicketsPerDay` (10) and `Limits:DemoTicketsPerDay` (20) per Customer, `Llm:DailyCallCap` (200 LLM calls per UTC day, persisted in `LlmUsages`; set below the provider's free limit). Over the global cap Tickets are saved and stay Untriaged. Auto-drafts: `Llm:AssistCeiling` (150, background work stops here), `Limits:AssistsPerDay` (20 per Customer) / `Limits:DemoAssistsPerDay` (40, one demo pool), `Assist:MaxPerTicket` (10); over any cap the draft is Skipped. `Assist:SummaryMinReplies` (4): from that many Replies the same call also writes a staff-only Ticket Summary.
- Knowledge Base (embeddings, pgvector `vector(768)`, fixed in code as `Kb.Dimensions`): `Llm:EmbeddingModel` (`gemini-embedding-001`, set in `appsettings.json`), `Kb:ChunkChars`/`Kb:ChunkOverlap` (1200/200), `Kb:EmbedBatchSize` (32), `Kb:MaxArticleChars` (100000), `Limits:KbUploadsPerDay` (20 per Admin). Embedding calls take from the same `Llm:DailyCallCap` via `LlmBudget`. Suggested Replies: `RateLimit:SuggestionsPerMinute` (5, per user), `Limits:SuggestionsPerDay` (20) / `Limits:DemoSuggestionsPerDay` (100) per user, `Kb:TopK` (4), `Kb:RelativeMargin` (0.08, drop Articles whose closest chunk is farther than best+margin), `Kb:MaxDistance` (unset, absolute cutoff; calibrate against real Gemini before setting), `Suggest:TimeoutSeconds` (30); each suggestion costs two shared LLM calls (embed query + chat). Seeded demo Articles live in `backend/AgileDesk.Api/KbSeed/*.md`. Needs the `pgvector/pgvector` image locally (compose) and Neon (extension is created by the migration).
- Deploy: release PR `staging` -> `main` -> CI -> Render (`render.yaml`, service `agile-desk-oregon`, region Oregon because Gemini rejects Singapore) -> Neon (Singapore). `ConnectionStrings__Default` is set in the Render dashboard.

Frontend is pinned to TypeScript 5.9: `openapi-typescript` needs the JS compiler API, which TS 7 lacks.

## Conventions

- Conventional Commits for commit messages and PR titles: `type(scope): description` (`feat`, `fix`, `docs`, `chore`, `refactor`, `test`, `ci`), lowercase, imperative, no trailing period. Use `!` or a `BREAKING CHANGE:` footer for breaking changes. Enforced by commitlint: a `commit-msg` hook locally, and the `commits` CI job (PR title + every commit).
- Branches: never commit or push to `main`, and never open, retarget or merge a PR whose base is `main` unless its head is `staging` (the release PR). A PR with base `main` and any other head is a mistake: stop and fix the base. If a PR's base branch was deleted, recreate that branch instead of retargeting to `main`. Every change goes on a branch cut from `staging` with a PR into `staging` (merge commits, don't delete branches). Deploy by opening one release PR `staging` -> `main`; Render redeploys on merge. If `staging` is missing on the remote, recreate it from `main` before opening PRs, so nothing gets retargeted to `main`. Check `git branch --show-current` before committing.
- Commit message bodies: every line max 100 characters (commitlint `body-max-line-length`). End commits and PR bodies with the attribution lines from the session reminder.
- Never put the public demo URL in the repo, README, PRs or docs (abuse of the free LLM quota). The site sends `noindex`.
- Link issues with closing keywords (`Closes #N`) in the PR body, only when merging really finishes the issue.

## Architecture

AI support help desk, portfolio project. Monorepo, shipped as **one Docker image on one host**:

- `backend/` — .NET 10, ASP.NET Core Minimal APIs, single project (`AgileDesk.Api`) plus `AgileDesk.Api.Tests`. EF Core + Npgsql on PostgreSQL with pgvector (Neon in prod, `pgvector/pgvector` in Docker locally). SignalR for live ticket updates. ASP.NET Core Identity core services with our own `/api/auth` endpoints (not `MapIdentityApi`: it cannot assign Roles and exposes email/2FA flows we have no sender for), cookie auth, one Role per account: Customer / Agent / Admin (Admin passes the Agent policy). Data Protection keys live in the DB so cookies survive restarts. LLM calls go through `Microsoft.Extensions.AI` with an OpenAI-compatible client; provider = config (endpoint, model, API key). Default: Gemini free tier (owner's key) in dev and prod; Ollama optional locally (`--profile ai`). Tests use a fake LLM, so CI needs no key.
- `frontend/` — Vite + React + TypeScript, TanStack Query, Tailwind + shadcn/ui, `@microsoft/signalr`. Built into the API's `wwwroot` and served by the .NET app, so everything is same-origin (no CORS; Identity cookies just work). In dev, Vite proxies `/api` and `/hubs` to the backend.
- API types: the backend emits `openapi.json` at build time (`Microsoft.Extensions.ApiDescription.Server`); the frontend generates TS types from that file. Don't hand-write API types.

## Invariants

- AI triage runs in a background worker (`BackgroundService` + `Channel<T>`), never on the request path. If the LLM fails or times out, the ticket is still saved with triage marked pending — never lose a ticket to an AI error.
- AI endpoints are rate-limited (built-in rate limiter) with a per-user daily cap, to protect the free LLM quota on the public demo.
- Suggested Replies, Ticket Summaries and Internal Articles never appear in Customer responses. Drafts are written in the background and stored per Ticket for staff (ADR 0002). Only the AI Assistant may send one without an Agent, and only through every gate in ADR 0003, from Public Articles. Internal Notes never enter a prompt.
- Secrets: `dotnet user-secrets` locally, env vars in prod; only `.env.example` is committed.

## MVP scope

Domain vocabulary and rules live in `CONTEXT.md`; scope boundaries in `docs/adr/`.

In: Customer self-signup, Admin-managed Agents, Tickets with Replies and Internal Notes, Status transitions, shared Queue with optional Assignee, AI Triage (structured JSON constrained to the fixed values, plus Triage Rationale), live updates via SignalR, Knowledge Base (Admin-uploaded Articles, chunked and embedded into pgvector) with RAG Suggested Replies for Agents.

Implementation decisions:

- AI Triage: up to 3 attempts, then the Ticket stays Untriaged for manual Triage. Customer text goes into the prompt delimited as data; reject any output outside the allowed values.
- Queue default: Open Tickets, Untriaged first, then Priority (Urgent first), then oldest first. Filters: Status, Assignee (Mine / Unassigned / All), Category.
- Demo: the login page lists public demo accounts, one per Role (Customer, Agent, Admin), seeded at startup from `Seed:DemoAccounts` in `appsettings.json` (`GET /api/auth/demo-accounts`). Visitors can also self-signup as Customers. The real Admin is a separate account whose credentials come from secrets, never seeded publicly. A daily reset (`DemoReset.cs`, `Demo:Reseed`, on in `appsettings.Production.json`; runs on the first wake of each UTC day; real Admin can trigger it in Settings) deletes all Tickets, self-signed-up Customers and anything demo accounts created, then seeds sample Tickets. Demo accounts carry `IsDemo`. All staff, demo included, see every Ticket (single organization; no demo/real split), so the signup page must warn visitors not to enter personal info (added in #6). `Demo:Enabled` (on in `appsettings.json`) gates seeding and the public list. Caveat for #11: the public demo Admin must not be able to touch the real Admin or non-demo accounts.

Also in: AI Assistant replies to Customers (ADR 0003): switch in Settings (real Admin; `Bot:Enabled` is the default: off, on in `appsettings.Production.json`; visitor-uploaded Articles never ground its Replies), `Bot:MaxRepliesPerTicket` (2), `Bot:MaxDistance` (unset; calibrate against real Gemini).

Deferred: re-Triage on later Messages, Customer history as Triage context, email notifications, attachments, SLAs, multi-tenancy (ADR 0001).

## Agent skills

### Issue tracker

Issues are tracked in this repo's GitHub Issues via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: needs-triage, needs-info, ready-for-agent, ready-for-human, wontfix. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` + `docs/adr/` at the repo root. See `docs/agents/domain.md`.

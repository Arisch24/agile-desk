# Plan: Accounts — Customer self-signup, login, Roles, seeded Admin and demo Agent (#3)

Goal: Customers sign up and log in with cookie auth; every account has exactly one Role (Customer / Agent / Admin, per `CONTEXT.md`); Admin seeded from secrets, demo Agent seeded with public creds shown on the login page; each Role lands on its own home. First real UI, so Tailwind + shadcn/ui arrive here.

Depends on #2's `MigrateOnStartup` hosted service (seeding runs right after migrating). If #3 lands first, bring that hosted service along.

## Decision: own auth endpoints, not `MapIdentityApi`

`MapIdentityApi`'s `/register` can't assign a Role or display name, and it exposes email-confirm / forgot-password / 2FA endpoints we have no email sender for. Use Identity's core services with four small endpoints instead. Update `AGENTS.md` (it currently says `MapIdentityApi`).

## Backend

- `AppUser : IdentityUser` + `DisplayName` (required, ≤ 100).
- `AppDbContext : IdentityDbContext<AppUser>`; migration `Identity`.
- Services: `AddIdentityCore<AppUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>().AddSignInManager()`, `AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies()`.
- Cookie: HttpOnly, `SameSite=Lax`, Secure outside dev. Override redirect events → **401** (not logged in) / **403** (wrong Role); an API must never 302 to a login page.
- Lockout on failed logins (Identity lockout, `lockoutOnFailure: true`).
- Built-in rate limiter, fixed window per IP, on `/api/auth/*` (public demo: slow brute force and signup spam).
- **Data Protection keys persisted to the DB** (`PersistKeysToDbContext`). Without it every Render restart/sleep rotates keys and logs everyone out.
- CSRF: cookie auth + JSON-only endpoints + `SameSite=Lax` (cross-site JSON POST needs a CORS preflight we never allow). No antiforgery tokens for now.
- Roles: constants `Customer`, `Agent`, `Admin`. Policies: `Customer` → Customer; `Agent` → Agent **or Admin** (an Admin is an Agent); `Admin` → Admin.
- Endpoints (`/api/auth`):
  - `POST /register` `{email, password, displayName}` → creates **Customer only**; 400 with Identity's errors (duplicate email, weak password). No way to register as Agent/Admin.
  - `POST /login` `{email, password}` → sets cookie; 401 on bad creds or lockout (same message, no account enumeration).
  - `POST /logout` → clears cookie.
  - `GET /me` → `{id, email, displayName, role}`; 401 when anonymous.
  - `GET /demo-login` → `{email, password}` of the demo Agent (public by design; single source of truth for the login page).
- Seeding (idempotent, after migrate):
  - Roles.
  - Admin from `Seed:AdminEmail` / `Seed:AdminPassword` (user-secrets in dev, Render env `sync: false` in prod). Missing config → skip with a warning log, never a default password.
  - Demo Agent from `Seed:DemoAgentEmail` / `Seed:DemoAgentPassword` in `appsettings.json` (public on purpose).
  - #13's reseed reuses this.

## Frontend

- Tailwind (Vite plugin) + `shadcn` init; components: Button, Input, Label, Card, Form errors.
- React Router (declarative mode).
- Auth state: TanStack Query `["me"]`; 401 → logged out. Login/logout/register invalidate it.
- Routes:
  - `/login`: form + "Try as demo Agent" card showing creds from `/api/auth/demo-login` with a one-click fill.
  - `/signup`: Customer signup.
  - `/tickets`: Customer home (placeholder until #4).
  - `/queue`: Agent/Admin home (placeholder until #5).
  - `RequireRole` wrapper: anonymous → `/login`; wrong Role → that Role's home.
- Header: display name + Role + logout.
- Regenerate API types.

## Tests

- Backend (`ApiFactory`, real Postgres):
  - register → `/me` returns Customer; duplicate email → 400.
  - login wrong password → 401; correct → cookie works on `/me`.
  - anonymous `/me` → 401 (not 302).
  - seeded demo Agent → `/me` role Agent; Admin seeded when config set, skipped when not.
  - Role-protected endpoint test: no protected feature endpoint exists yet; first real check lands in #4 (Agent → `POST /api/tickets` → 403). Note this on the issue.
- Frontend: login error shown on 401; `RequireRole` redirects anonymous → `/login`.

## Verification

1. Sign up as a Customer → land on `/tickets`; refresh → still logged in.
2. Log in as demo Agent from the login card → land on `/queue`.
3. Log in as Admin (dev secrets) → `/queue`.
4. Restart the API → still logged in (keys persisted).
5. Prod: cookie is `Secure` behind Render (forwarded headers from #2).

## Risks

- Seeding Admin needs secrets in both dev and Render; README must say so.
- No email confirmation: anyone can sign up with any address. Acceptable for a demo; never send email to those addresses later without confirming.

## Revision: demo account per Role

The single demo Agent became one public demo account per Role (Customer, Agent, Admin), configured in `Seed:DemoAccounts` and seeded at startup. `GET /api/auth/demo-login` became `GET /api/auth/demo-accounts` (a list), and the login page offers one-click sign-in per account. The real Admin stays separate and secret-backed.

Demo accounts carry an `IsDemo` flag (migration `DemoFlag`) and `Demo:Enabled` gates both seeding and `GET /api/auth/demo-accounts`. Accounts seeded earlier are marked on the next startup.

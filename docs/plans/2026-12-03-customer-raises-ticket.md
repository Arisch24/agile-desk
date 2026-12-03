# Plan: Customer raises a Ticket and sees their own Tickets (#4)

Goal: a Customer raises a Ticket (subject + first Message, Status Open), lists their own Tickets and reads a Ticket's thread. Another Customer's Ticket is a 404. Vocabulary per `CONTEXT.md`.

Out of scope: Agent access (#5), posting further Messages / Internal Notes / Status changes (#6), Triage fields (#8), rate limiting (#12), live updates (#10).

## Backend

- Entities (migration `Tickets`):
  - `Ticket`: `Id` (int identity, shown as `#123`), `CustomerId` (FK → `AppUser`), `Subject` (≤ 200), `Status` (enum `Open | Pending | Resolved`, stored as string), `CreatedAt`, `UpdatedAt`.
  - `Message`: `Id`, `TicketId`, `AuthorId` (FK → `AppUser`), `Body` (≤ 5000), `Kind` (enum `Reply | InternalNote`, string), `CreatedAt`. No update/delete paths, ever (Messages are immutable).
  - Index `(CustomerId, UpdatedAt)` for "My Tickets".
- Validation: .NET 10 built-in Minimal API validation (`AddValidation()` + DataAnnotations); trim, reject blank. 400 ProblemDetails.
- Endpoints, `Customer` policy:
  - `POST /api/tickets` `{subject, message}` → 201 `TicketDetail`. Creates Ticket (Open) + first Message (Reply, authored by the Customer) in one `SaveChanges`. #8 hooks Triage enqueue here.
  - `GET /api/tickets/mine` → `TicketSummary[]` (`id, subject, status, createdAt, updatedAt`), most recently updated first. No pagination yet (`// shortcut: unpaged; add cursor paging when a Customer can plausibly have > 100 Tickets`).
  - `GET /api/tickets/{id}` → `TicketDetail` (`id, subject, status, createdAt, messages[{id, authorDisplayName, authorIsCustomer, body, createdAt}]`). Query filters by `Id && CustomerId == current user` → **404** if missing or not theirs (no 403: don't reveal existence).
- Agents cannot raise Tickets (Q21): `Agent` → `POST /api/tickets` → 403. This is the first Role-protected endpoint test (#3 deferred it here).
- Keep `GET /api/tickets/{id}` shape reusable: #5 adds the Agent path, #6 filters Internal Notes for Customers.

## Frontend

- shadcn: Textarea, Badge (Status), Card.
- `/tickets`: My Tickets list; empty state "No Tickets yet" + "New Ticket" button. Status badge, subject, relative updated time.
- `/tickets/new`: subject + message form, client-side length limits mirroring the API, server 400s shown inline; on success → `/tickets/:id`.
- `/tickets/:id`: subject, Status badge, thread (author display name, time, body as plain text, never HTML). 404 → "Ticket not found".
- All under `RequireRole("Customer")`. Regenerate API types.

## Tests

- Backend (real Postgres):
  - create → 201, Status Open, one Reply by the Customer.
  - blank subject / over-length message → 400.
  - list returns only own Tickets, newest-updated first.
  - Customer B `GET` Customer A's Ticket → 404.
  - Agent `POST /api/tickets` → 403; anonymous → 401.
- Frontend: form shows API validation error; list renders empty state and items.

## Verification

1. As a Customer: raise a Ticket → lands on its page, Status Open, first Message shown.
2. List shows it; a second Customer can't see it in their list or by URL.
3. Demo Agent hitting the create endpoint gets 403.
4. Message body with `<script>` renders as text.

## Risks

- `int` Ids are guessable; safe because every read is owner-filtered (tested).
- Ticket creation is not yet rate-limited: until #12 lands, don't share the public URL widely.

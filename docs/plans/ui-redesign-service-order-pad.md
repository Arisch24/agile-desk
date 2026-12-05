# Plan: app UI redesign: "Service Order Pad" (impeccable, Operate)

Goal: replace the stock shadcn-neutral look with one committed visual world across every signed-in screen, without changing behaviour, routes, API calls or `CONTEXT.md` vocabulary. Each slice is one PR into `staging`; then one `staging → main` PR.

## Already decided (impeccable setup ran 2026-12-06)

- **Context:**
  - `frontend/PRODUCT.md` written from a user interview.
  - Positioning: "AI triages every Ticket and drafts grounded replies, but a human always decides".
  - Audience: recruiter first, engineers second.
  - Role emphasis: full-stack .NET + TS + applied AI.
- **Mode:** Operate (code-led; no image generation in this harness).
- **World:** locked by the user on the decision page: **Service Order Pad**, the impeccable pick over the rolled "Station Timetable". Direction contract in `frontend/.impeccable/surfaces/src-layout-tsx.md` (seed:9bfab4c8865fc2eb). Read it before every slice; never copy it into source.
- **Direction in one breath:**
  - Every Ticket is a work order on off-white form stock (#fbfaf6) in navy ink (#1c2a4a).
  - **Staff-only content always sits on carbon yellow (#f6e27a):** Internal Notes, Triage, Assignee, AI drafts. That is the signature move, the privacy model made visible.
  - Admin-only areas carry pink copy (#f2b8c6).
  - Ballpoint blue (#2b5fd9) only on primary actions and links.
  - Hairline printed rules, boxed labelled fields, monospaced serials (`#0042`), square corners, one workhorse neo-grotesk with tabular figures.
  - Standard web controls throughout (restyled shadcn primitives), never form-paper costumes.
- **Raises kept from declined challengers:**
  - one strict shared column grid
  - right-aligned running totals (counts per Status, remaining daily quota)
  - hierarchy by scale contrast
  - states as printed marks (hairlines, zero radius)
  - a focused row lifts

## Rules for every slice

- Before any UI edit: run `impeccable context` from `frontend/` (loads PRODUCT.md, the surface brief and later DESIGN.md). Then read `reference/craft-floor.md` and `reference/operate.md` in the impeccable skill dir.
- Restyle shadcn primitives in `components/ui/*` and tokens in `index.css`; don't swap libraries. Keep every `aria-*`, label and role that tests query. Tests must stay green unchanged unless copy changes on purpose.
- Every interactive component ships default / hover / focus-visible / active / disabled / loading / error. Skeletons, not spinners. 150–250 ms motion, state only; honour `prefers-reduced-motion`.
- WCAG 2.2 AA contrast. Check navy on yellow and blue on off-white especially.
- Done = `pnpm -C frontend test`, `pnpm -C frontend lint`, `pnpm -C frontend build` pass, plus the visual check below.
- Visual check per slice, against `pnpm -C frontend dev` + API, logged in via demo accounts:
  - `"<impeccable>/scripts/impeccable" shot <url>` at desktop 1440 and mobile 390.
  - `"<impeccable>/scripts/impeccable" detect --json` on changed files; fix the mechanical findings.
  - Captures go to `frontend/.impeccable/review/`, which is gitignored by impeccable itself.

## Slices

### 1. Foundation: tokens, type, primitives (`feat(ui): service order pad tokens and primitives`)

- `index.css`:
  - Replace the neutral oklch tokens with the world palette as semantic tokens: `--ground`, `--ink`, `--carbon`, `--copy-pink`, `--action`, `--rule`, plus state tokens success / warning / danger / info tuned to the palette.
  - Radius 0.
  - Hairline border token.
  - Tabular-nums utility.
  - Pick the workhorse neo-grotesk and a mono for serials, via `@fontsource`. Avoid impeccable's banned defaults list (no Inter-as-display, IBM Plex, Space Grotesk, DM Sans…); Geist may stay only if chosen deliberately.
- Restyle `components/ui`: button, input, textarea, card, badge, tabs, alert, dropdown-menu, label, separator, skeleton.
- Add a `Field` (boxed labelled form field) and a `Serial` (`#0042`) primitive.
- Delete no component. No page changes beyond what token swaps cause.
- Check: shot the Login and Queue pages; they should already read as the world.

### 2. Shell (`feat(ui): order-pad app shell`)

- `Layout.tsx`:
  - Navy top bar: product mark, primary nav per Role (Queue, Knowledge base, Staff; My Tickets for Customers), user menu with a Role tag. The Admin tag is pink.
  - Content on the shared 12-column grid.
  - Visible focus ring.
- Mobile: nav collapses into the existing dropdown pattern.
- Live-connection state (from `live.ts`) as a small printed mark in the bar: connected / reconnecting.

### 3. Queue (`feat(ui): queue as order stubs`)

- Status tabs with right-aligned counts. Assignee + Category filters stay URL-synced (existing tests).
- Rows as order stubs: serial, Subject, Customer, Category / Priority / Sentiment as boxed fields (AI-set marked with a small "AI" pencil mark, Agent-set plain), Assignee, age in tabular figures. The Untriaged badge on carbon yellow.
- Focused or hovered row lifts. Empty state teaches the filters. Loading = skeleton rows.

### 4. Agent Ticket view (`feat(ui): ticket as work order`)

- Header block: serial, Subject, Status, Customer fields.
- Thread: Customer and Agent Replies on white sheets. **Internal Notes on carbon yellow with "Internal" printed.**
- Staff side panel on carbon yellow: Triage (with the AI Triage Rationale labelled as the AI's), Assignee picker.
- Composer: Reply / Internal Note toggle, where the composer surface itself turns carbon yellow for a Note. "Suggest reply" draft and its sources sit on yellow until sent.
- Error states for 429/502/503 suggestions are honest and inline (prod currently 502s; don't hide it).
- Keep `queue.test.tsx` and `suggest.test.tsx` passing.

### 5. Customer screens (`feat(ui): customer copy of the order`)

- My Tickets, Ticket, New Ticket: **only white-sheet surfaces, never yellow.** Customers never see the carbon, which is the signature move's proof.
- New Ticket quota errors (429 `detail`) shown as a printed notice; keep `newticket.test.tsx` and `tickets.test.tsx` green.
- Signup keeps the "public demo: don't enter personal info" notice, made prominent.

### 6. Admin screens (`feat(ui): admin pink copy`)

- Staff and Knowledge Base on pink-copy accents:
  - Staff: table, create form, confirm before deactivating; inactive rows struck like a cancelled order.
  - Knowledge base: Pending / Ready / Failed as printed status marks, file upload field.
- `KbArticle.tsx`: plain-text article as a filed document.
- Keep `staff.test.tsx` and `kb.test.tsx` green.

### 7. Auth pages + finish (`feat(ui): auth pages and design system record`)

- Login / Signup in the world. Demo accounts as three stubs (white Customer, yellow Agent, pink Admin), matching the landing page's stubs.
- **Finish (required by impeccable, not optional):**
  1. `impeccable first-viewport <queue url> --thesis <queue table selector> --action <first row link> --capture .impeccable/review`, plus shots of Ticket, Staff, Knowledge base and Login at 1440 and 390, and one interaction pass: dropdown open, focus, error, empty, overlong Subject.
  2. Spawn the `impeccable:impeccable-finish-reviewer` agent (fresh context) with: the request, `PRODUCT.md`, the direction contract path, the screenshot paths, the detector findings, a code-led / no-image-gen note, and the craft-floor path. Act on its disposition (ship / fix / rebuild / recapture).
  3. Spawn `impeccable:impeccable-documenter` to write **`frontend/DESIGN.md` + `frontend/.impeccable/design.json`** from the built world. Not before: DESIGN.md records the shipped system.
- Commit `PRODUCT.md`, `DESIGN.md`, `.impeccable/surfaces/`, `.impeccable/design.json` (not `.impeccable/questions|review|mocks`).

## Risks

- **Contrast:** navy #1c2a4a on carbon #f6e27a and blue on off-white must pass AA. Adjust lightness, not hue.
- **Costume drift:** the world lends type, palette, density and one move only. No ruled-paper textures behind tables, no fake carbon smudges, no handwriting fonts.
- **Tests query by role/label:** keep accessible names stable.
- **Live AI is down in prod (502):** design the error states, don't depend on success for screenshots. Use local dev with the fake or a key.

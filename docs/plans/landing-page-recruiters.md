# Plan: public recruiter landing page at `/` (impeccable, Persuade)

Goal: a first-time visitor knows within seconds what Agile Desk is, believes it's real, and logs in as any Role in one click. Engineers then find the stack and the repo. One PR per slice into `staging`.

**Blocked by:** slice 1 of `ui-redesign-service-order-pad.md` (world tokens and primitives). The landing page uses the same world.

## Already decided (impeccable setup ran 2026-12-06)

- **Context:** `frontend/PRODUCT.md`, the same interview as the redesign. Audience is recruiters first, engineers second. Nothing may be invented: no testimonials, users or metrics.
- **Mode:** Persuade, code-led (no image generation in this harness).
- **World:** Service Order Pad (locked for the whole product).
- **Structure:** locked by the user on the decision page: **Tear-off Stub Rack** (dealt lead). Direction contract in `frontend/.impeccable/surfaces/src-pages-landing-tsx.md` (seed:eaf12bfcd5bbf768). Read it before every slice; never copy it into source.
- **Composition in one breath:**
  - The page _is_ one work order.
  - The first viewport is a single order sheet: header fields hold "Agile Desk" and the positioning as the job description.
  - Its right edge is joined by a printed perforation to three tear-off **stubs that are the demo-login buttons**: Customer (white), Agent (yellow, primary), Admin (pink). Each says what you'll see.
  - GitHub and LinkedIn are small "Filed by" fields.
  - Below come feature sheets as evidence pages (AI Triage, Live updates, Knowledge Base + Suggested Replies), then a stack strip and a repo close.
- **Mode rules to respect** (from `mode-persuade.md`):
  - No split hero with a badge row, no centred headline over a row of equal cards.
  - The world carries the page: stubs are real buttons, form fields are real text.
  - The section below the fold starts as a section.
  - The object keeps its real form: one order, seen once.

## Rules for every slice

- Before any UI edit: run `impeccable context` from `frontend/` (pass `--target src/pages/Landing.tsx`), then read the skill's `reference/craft-floor.md` and `reference/mode-persuade.md`.
- **No dependency on live AI.** Triage and Suggest currently 502 in prod. Feature sheets show _static, authored_ illustrations of a Ticket's states, labelled "Sample", never fetched.
- **Placeholders:** GitHub URL, LinkedIn URL, screenshots. Keep them in one `landing.ts` config object and show visibly marked fallbacks until filled. Don't fabricate a handle.
- Done = `pnpm -C frontend test`, `pnpm -C frontend lint`, `pnpm -C frontend build` pass, plus the visual check below.
- Visual check per slice: `"<impeccable>/scripts/impeccable" first-viewport http://localhost:5173/ --thesis "[data-thesis]" --action "[data-primary-stub]" --capture .impeccable/review`. It writes `desktop.png` / `mobile.png`, checks the fold and that the action is live. Then run `impeccable detect --json` on changed files.

## Slices

### 1. Route + first viewport (`feat(landing): order sheet hero with demo stubs`)

- `App.tsx`: index route renders `Landing` for anonymous visitors. Signed-in users keep today's redirect to their Role's home. `/login` is unchanged.
- `Layout.tsx`: the landing page renders without the app shell. Use a separate layout route, so the app nav doesn't show.
- `pages/Landing.tsx` + `landing.ts` (placeholder links):
  - Header fields: name, positioning line, "Filed by" GitHub / LinkedIn.
  - Perforation.
  - Three stubs from `GET /api/auth/demo-accounts`: click → `POST /api/auth/login` → invalidate `["me"]` → navigate to `homeFor(role)`, the same flow as the Login page's demo cards, extracted into a shared `useDemoLogin` hook. Disabled + "Signing in…" while pending; error printed on the stub.
- **Cold-start honesty:** Render free tier sleeps, so show "Waking the server…" on the stubs if `/demo-accounts` takes > 2 s.
- Mobile 390: the sheet stacks, and the stubs move below the header as a perforated strip, still the first thing after the positioning.
- Test `landing.test.tsx` (stubbed fetch like `App.test.tsx`):
  - three stubs render from the API
  - clicking Agent posts login and lands on `/queue`
  - an anonymous visit to `/` shows the landing, not `/login`

### 2. Feature sheets (`feat(landing): evidence sheets`)

- Three sheets in the world, each a static authored sample with a short caption in `CONTEXT.md` vocabulary:
  - **AI Triage:** a sample Ticket with Category / Priority / Sentiment boxes stamped "AI" and the Triage Rationale; one field overridden by an Agent.
  - **Live updates:** two panes (Agent Queue, Customer Ticket) with the same Reply appearing in both, as a static before/after, with a reduced-motion-safe 200 ms transition at most.
  - **Knowledge Base + Suggested Replies:** a draft on carbon yellow with its cited source Articles, and "never auto-sent" printed on it.
- Each sheet ends with a link into the demo stub that shows it live (Agent for Triage/Suggest, Customer for Live).
- Test: the sheets render without any network call except `/demo-accounts`.

### 3. Stack strip + close (`feat(landing): stack and repo close`)

- Stack strip as an itemised "parts used" list:
  - .NET 10 Minimal API
  - EF Core + PostgreSQL / pgvector
  - SignalR
  - Microsoft.Extensions.AI (Gemini)
  - React 19 + TypeScript + Vite
  - TanStack Query
  - Tailwind / shadcn
  - Testcontainers + Vitest
  - Docker on Render + Neon

  Text only, no logo soup.

- Close: repo link (placeholder until confirmed), "Read the ADRs", and a repeated stub strip.
- Footer: demo-data privacy note ("public demo: don't enter personal info").
- `index.html`: real `<title>`, meta description, Open Graph tags (OG image placeholder until screenshots are decided).

### 4. Finish (`chore(landing): finish review`)

1. Capture desktop 1440, mobile 390 and one interaction pass: stub hover / focus / pending / error, cold-start state.
2. Spawn `impeccable:impeccable-finish-reviewer` (fresh context) with: the request, `PRODUCT.md`, the direction contract, the screenshots, the detector findings, a code-led / no-image-gen note, and the craft-floor path. Act on the disposition.
3. Spawn `impeccable:impeccable-documenter` to merge the landing page's additions into `frontend/DESIGN.md` (choose **merge**, since the redesign wrote it).
4. On a Persuade surface, verify the mode did its job: name what it is, why it matters and what to do, from the first viewport alone.

## Pending from the user

- GitHub and LinkedIn URLs.
- Whether to use real screenshots (if yes: capture from the redesigned app with demo data, embed with provenance, replace the static samples or sit beside them).
- OG image.

---
version: 1
slug: "src-pages-landing-tsx"
primary_target: "src/pages/Landing.tsx"
related_targets: []
---

# Surface: public landing page `/`

Scope: new public route `/`; signed-in users go straight to their Role's home. Mode: Persuade. Build path: code-led (no image generation).

Audience and job: recruiters first (under a minute: what is it, is it real, try it, find the owner), engineers second (stack, architecture, repo, tests).

Proof: the live demo itself (one-click login per Role via `GET /api/auth/demo-accounts`), the public repo, CI, tests, ADRs. No testimonials, users or metrics: never invent them. GitHub / LinkedIn URLs and screenshots are pending: use clearly marked placeholders. Nothing may depend on live AI working.

## Direction contract

THESIS: The page is a single work order whose tear-off stubs are the demo logins. You try it before you read about it. It refuses the split hero with a badge row and a row of equal feature cards.

OWN-WORLD: the app's Service Order Pad world at full coverage:

- Form-stock ground and navy ink.
- Perforation lines and serial numbers.
- Carbon yellow and pink copy sheets as real surfaces, not accents.
- Ballpoint blue only on actions.

STORY:

- The visitor understands: an AI help desk where a human always decides.
- The visitor believes it because they can log in as any Role in one click.
- Then they act: tear off a stub, or read the stack and open the repo.

FIRST VIEWPORT: one order sheet fills the viewport.

- Its header block: "Agile Desk" with the one-line positioning as the job description, filled into form fields.
- Its right edge: joined by a printed perforation, a column of three stubs (Customer white, Agent yellow, Admin pink), each a button with what you'll see.
- GitHub / LinkedIn as small "Filed by" fields.
- Primary action: the Agent stub.

Below: feature panels, each sheet an evidence page:

- AI Triage
- Live updates
- Knowledge Base + Suggested Replies

Then a stack strip and the repo close.

FORM: Tear-off Stub Rack, position 4 on my ordered list (dealt lead), seed:eaf12bfcd5bbf768.

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

---
version: 1
slug: "src-layout-tsx"
primary_target: "src/Layout.tsx"
related_targets:
  [
    "src/pages/Queue.tsx",
    "src/pages/AgentTicketPage.tsx",
    "src/pages/Staff.tsx",
  ]
---

# Surface: app UI (all signed-in screens)

Scope: Layout shell, Queue, Agent Ticket view, Customer My Tickets / Ticket / New Ticket, Staff, Knowledge Base, Login and Signup. Mode: Operate. Build path: code-led.

Audience and job: Agents and Admins work the shared Queue all day (scan, open, reply, note, triage, assign, resolve). Customers raise and follow their own Tickets. Recruiters arrive through demo logins and must find their way around without instructions.

Constraints: `CONTEXT.md` vocabulary; standard web controls (shadcn primitives restyled, not replaced); WCAG 2.2 AA; AI states can fail and must show honestly; no regressions in existing Vitest tests.

## Direction contract

THESIS: Every Ticket is a work order. The Customer's copy is the white top sheet; what only staff see is the yellow carbon beneath. It refuses the grey side rail + indigo accent help-desk default.

OWN-WORLD:

- Ground: off-white form stock (#fbfaf6).
- Navy ink (#1c2a4a) for text and rules.
- Carbon yellow (#f6e27a) owns every staff-only surface: Internal Notes, Triage, Assignee.
- Pink copy (#f2b8c6) marks Admin-only areas.
- Ballpoint blue (#2b5fd9) only for primary actions and links.
- Hairline printed form rules, boxed labelled fields, monospaced serial numbers (#0042), square corners.
- One workhorse neo-grotesk.

STORY: Agents see at a glance what is waiting and what the AI thinks, and act. Customers never see the carbon.

FIRST VIEWPORT (Queue):

- Navy top bar with the nav and the user's Role tag.
- Status tabs with right-aligned counts.
- Filter row.
- Queue rows as order stubs: serial, Subject, Customer, Category / Priority / Sentiment boxes (AI-set values marked "AI" like a pencilled note), Assignee, age.
- Primary action: open the row.

Signature move: staff-only content always sits on carbon yellow, so the white/yellow split is the privacy model made visible.

FORM: Service Order Pad, position 1 on my list (picked over the roll), seed:9bfab4c8865fc2eb.

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance

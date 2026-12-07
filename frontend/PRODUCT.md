# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

- **Recruiters and hiring managers** (primary for the public landing page). Often non-specialists. They skim for under a minute, decide whether the project is real, try a one-click demo login, and click through to the owner's GitHub / LinkedIn.
- **Engineers reviewing the owner** (secondary). Technical interviewers who want the architecture, stack choices, tests and repo. The demo is secondary for them.
- **In-app roles** (the product itself): Customers raise and follow their own Tickets. Agents work the shared Queue: Replies, Internal Notes, Status, Assignee, Triage. Admins also manage staff and the Knowledge Base. Recruiters experience these through public demo accounts.

## Product Purpose

Agile Desk is a portfolio AI support help desk. It exists to show the owner can build and ship a complete, production-shaped full-stack product end to end: .NET 10 backend, React/TypeScript frontend, PostgreSQL + pgvector, applied LLM features. Success is a reviewer understanding what it is within seconds, trying it live, and trusting the engineering behind it.

## Positioning

A help desk where AI triages every Ticket and drafts grounded replies, but a human always decides. AI fields are labelled and overridable, drafts are sent by an Agent (an optional AI Assistant answers only from Public Articles, under strict gates), and it all runs on a free-tier stack.

The owner is positioned for full-stack .NET + TypeScript roles with applied-AI depth (all three weighted, none dropped).

## Operating Context

- Live at https://agile-desk-oregon.onrender.com (Render free tier: cold starts after idle; Neon Postgres).
- Public demo accounts, one per Role (Customer, Agent, Admin), are listed by `GET /api/auth/demo-accounts` for one-click login. Visitors can also self-sign-up as Customers. All staff, demo included, see every Ticket, so visitors must be warned not to enter personal info.
- One Docker image: the .NET app serves the built SPA same-origin. Vite + React 19 + TS 5.9, Tailwind, shadcn/ui, TanStack Query, React Router, SignalR.

## Capabilities and Constraints

- Built:
  - Customer signup/login
  - Tickets with Replies and Internal Notes
  - Status (Open / Pending / Resolved)
  - shared Queue with filters (Status, Assignee, Category)
  - Assignee
  - AI Triage (Category, Priority, Sentiment, Triage Rationale) with Agent overrides and Triage Source labels
  - live updates via SignalR
  - Admin staff management
  - LLM quota protection
  - Knowledge Base + RAG Suggested Replies
- Domain vocabulary is fixed by `CONTEXT.md` (Ticket, Reply, Internal Note, Queue, Assignee, Triage, Untriaged…). UI copy must use it.
- AI features can be unavailable (no key, quota reached, provider errors). The UI must degrade honestly: Tickets stay Untriaged and suggestion errors are shown. Nothing on the landing page may depend on AI working live.
- Undecided: the owner's GitHub and LinkedIn URLs, and whether to use real screenshots on the landing page. Leave placeholders.

## Evidence on Hand

- The running app and its demo accounts (real, demonstrable).
- The public GitHub repo with tests, CI and ADRs.
- No testimonials, users, metrics, logos or press exist. Never invent them.

## Product Principles

1. Human decides, AI assists: every AI output is labelled, explainable and overridable.
2. Show, don't claim: let visitors try the real thing in one click.
3. Honest under failure: free-tier limits and AI outages are visible states, never hidden or faked.
4. One vocabulary: the `CONTEXT.md` terms everywhere, in the API and the UI.

## Accessibility & Inclusion

Target WCAG 2.2 AA: keyboard-operable, visible focus, sufficient contrast, semantic landmarks. Respect `prefers-reduced-motion`.

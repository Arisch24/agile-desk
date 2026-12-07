# 0002: Suggested Replies are drafted in the background and stored

Each Customer Message queues a draft, kept on the Ticket (one per Ticket, overwritten), so an Agent finds it waiting.

- Rejected: on demand only. It costs Agent time on every Ticket.
- Storing is safe because drafts live in their own table and no Customer DTO reads it.
- Spend is bounded by a background ceiling, per-Customer and per-Ticket caps. Over any cap the draft is Skipped and not retried: tomorrow it would be stale.
- An Agent Reply deletes the draft. The button still regenerates one.

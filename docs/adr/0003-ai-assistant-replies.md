# 0003: The AI may reply to Customers, under strict gates

The draft the worker already writes is posted as a Reply only if all hold, re-checked under a row lock:

1. The Assistant is switched on and the Ticket is not Resolved.
2. No Agent has replied and nobody is assigned.
3. The Customer has not asked for a person.
4. It has replied fewer than `Bot:MaxRepliesPerTicket` times.
5. Triage is done, Priority is not Urgent, Sentiment is not Negative.
6. Retrieval used Public Articles only, within `Bot:MaxDistance` if set.
7. The model says it is answerable, no person is wanted, and it cites an Article.
8. The text is short plain text with no prompt fragments.

A failed verdict (2, 4, 5, 6, 7, 8) stops the Assistant on that Ticket permanently. A reply sets the Ticket Pending; it never resolves one.

Rejected: drafts only. It keeps Customers waiting for questions the Knowledge Base already answers.

Risk: a wrong answer is visible to a Customer. It is off by default until `Bot:MaxDistance` is calibrated.

Articles uploaded by a public demo account never ground a Reply: anyone can sign in as the demo Admin, so
the bot could otherwise be made to send a stranger's text to a Customer.

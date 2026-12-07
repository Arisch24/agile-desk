# Agile Desk

An AI-assisted support help desk for a single organization: its Customers raise Tickets, its Agents work them, and AI Triage classifies each new Ticket.

## Language

### People

**Customer**:
A person who raises Tickets and sees only their own. Signs up themselves.
_Avoid_: User, client, requester, end user

**Agent**:
A member of the organization's support staff who works Tickets. Accounts are created only by an Admin, and are deactivated rather than deleted; a deactivated Agent's Messages stay attributed to them and their Tickets become unassigned.
_Avoid_: Staff, operator, support rep

**Admin**:
An Agent who can also create, promote and deactivate Agents.
_Avoid_: Superuser, manager

**Role**:
Exactly one of Customer, Agent or Admin, held by each account.

### Tickets

**Ticket**:
One support request from one Customer: a subject plus a thread of Messages. Raised only by the Customer themselves, through the web app; never deleted, only Resolved.
_Avoid_: Case, issue, request, conversation

**Message**:
One entry in a Ticket's thread; either a Reply or an Internal Note. The Customer's first Message is the request itself. Messages are never edited or deleted.
_Avoid_: Comment, post

**Reply**:
A Message visible to the Customer.

**Internal Note**:
A Message visible only to Agents.
_Avoid_: Private comment, hidden reply

**Status**:
Where a Ticket is in its lifecycle: Open (needs Agent action), Pending (waiting on the Customer) or Resolved (done). A Customer Message moves it to Open, reopening a Resolved Ticket; an Agent Reply moves it to Pending unless the Agent resolves it. A Customer may resolve their own Ticket.
_Avoid_: State, Closed, New

**Queue**:
The shared list of Tickets all Agents work from.
_Avoid_: Inbox, backlog

**Assignee**:
The one Agent currently responsible for a Ticket; optional, and any Agent may take or reassign it.
_Avoid_: Owner, handler

### Triage

**Triage**:
Setting a new Ticket's Category, Priority and Sentiment. Done once by AI on creation, from the subject and first Message only; an Agent may override any field. Never shown to the Customer.
_Avoid_: Classification, tagging, routing

**Category**:
A fixed classification of what a Ticket is about: Billing, Technical, Account, Feature Request or Other.
_Avoid_: Topic, tag, type

**Priority**:
How urgently a Ticket needs attention: Low, Normal, High or Urgent.
_Avoid_: Severity, urgency

**Sentiment**:
The Customer's emotional tone in the request: Positive, Neutral or Negative. Recorded once when the Ticket is raised.
_Avoid_: Mood, tone

**Triage Source**:
Whether a Triage field was last set by AI or by an Agent.

**Triage Rationale**:
A one-line explanation, written by the AI, of why it chose a Ticket's Category, Priority and Sentiment. Seen only by Agents.

**Untriaged**:
A Ticket whose Triage fields are not yet set, because AI Triage is still running or has given up. Any Agent may triage it by hand.
_Avoid_: Unclassified, pending triage

### Knowledge Base

**Article**:
A Knowledge Base entry (title and body) written by an Admin, or seeded by the app for the demo. Seen by staff only, never by Customers. Internal Articles ground only staff drafts; Public Articles may also ground AI answers to Customers.
_Avoid_: Doc, page, FAQ

**Internal Article**:
An Article for staff and their drafts only. The default.

**Public Article**:
An Article an Admin marked as safe to ground AI answers shown to Customers. Customers still never see the Article itself.

**Knowledge Base**:
All Articles. One shared set for the single organization.
_Avoid_: Wiki, docs

**AI Assistant**:
Answers a Customer's Ticket from Public Articles when confident. Any Agent action or the Customer's request hands the Ticket to humans, for good.
_Avoid_: Bot, chatbot, auto-reply

**Ticket Summary**:
An AI-written recap of a Ticket's thread for staff taking it over. Never shown to the Customer.

**Suggested Reply**:
An AI draft of a Reply, written from the most relevant Articles when a Customer writes, and kept on the Ticket for staff. An Agent reviews and sends it; only the AI Assistant may send one by itself. Sending any Reply discards it.
_Avoid_: Auto-reply, bot answer

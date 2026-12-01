# Single organization, not multi-tenant

Agile Desk serves one organization's support desk: every Agent works for it and every Customer is its customer. We rejected multi-tenancy (many companies, each with their own Agents, Customers and settings) because it adds a tenant boundary to every table, query, auth check and AI prompt without making the AI features any more meaningful for an MVP. Adding tenancy later means touching every query, so treat this as a deliberate scope boundary rather than an oversight.

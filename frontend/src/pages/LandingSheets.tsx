import type { ReactNode } from "react";
import { Badge } from "@/components/ui/badge";

// Authored samples, never fetched: the page must read the same when the AI or the server is down.
function Sheet({
  title,
  caption,
  children,
}: {
  title: string;
  caption: string;
  children: ReactNode;
}) {
  return (
    <section className="grid gap-6 border-t border-ink py-12 lg:grid-cols-[20rem_1fr]">
      <div className="flex flex-col items-start gap-3">
        <h2 className="text-2xl font-semibold text-balance">{title}</h2>
        <p className="text-muted-foreground">{caption}</p>
        <a href="#try" className="text-primary underline">
          Try it with a demo stub
        </a>
      </div>
      <figure className="flex min-w-0 flex-col gap-2">
        {children}
        <figcaption className="text-xs text-muted-foreground">
          Sample
        </figcaption>
      </figure>
    </section>
  );
}

const paper = "border border-ink/40 p-4 text-sm";

export function LandingSheets() {
  return (
    <>
      <Sheet
        title="AI Triage, with the last word yours"
        caption="Each new Ticket gets a Category, Priority and Sentiment with a Triage Rationale. An Agent can override any of them."
      >
        <div className={`${paper} bg-card`}>
          <p className="font-medium">#0042 Charged twice this month</p>
          <div className="mt-3 flex flex-wrap gap-2 bg-carbon p-2">
            <Badge variant="secondary">Billing · AI</Badge>
            <Badge variant="destructive">Urgent · AI</Badge>
            <Badge variant="outline">Neutral · Agent</Badge>
          </div>
          <p className="mt-2">
            AI rationale: money is at risk because of a double charge.
          </p>
        </div>
      </Sheet>
      <Sheet
        title="Live on both sides"
        caption="A Reply appears for the Agent and the Customer without a refresh. Internal Notes stay on the staff copy."
      >
        <div className="grid gap-2 sm:grid-cols-2">
          <div className={`${paper} bg-carbon`}>
            <p className="font-medium">Agent view</p>
            <p className="mt-2">Reply: the refund is on its way.</p>
            <p className="mt-2">Internal Note: check last month too.</p>
          </div>
          <div className={`${paper} bg-card`}>
            <p className="font-medium">Customer view</p>
            <p className="mt-2">Reply: the refund is on its way.</p>
          </div>
        </div>
      </Sheet>
      <Sheet
        title="Drafts grounded in your Knowledge Base"
        caption="A Suggested Reply is written from matching Articles and names its sources. An Agent sends it. The optional AI Assistant answers on its own only from Public Articles, when confident."
      >
        <div className={`${paper} bg-carbon`}>
          <p className="font-medium">AI draft, for an Agent to review</p>
          <p className="mt-2">
            Duplicate charges are refunded to the same card within five working
            days.
          </p>
          <p className="mt-2">Based on: Refunds and billing cycles</p>
        </div>
      </Sheet>
    </>
  );
}

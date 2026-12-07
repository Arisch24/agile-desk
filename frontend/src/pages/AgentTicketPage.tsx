import { useQuery } from "@tanstack/react-query";
import { Link, useParams, useSearchParams } from "react-router";
import { api } from "@/api/client";
import type { components } from "@/api/schema";
import { TriagePanel } from "@/components/TriagePanel";
import { AssigneePicker } from "@/components/AssigneePicker";
import { AgentComposer } from "@/components/AgentComposer";
import { Serial } from "@/components/Serial";
import { StatusBadge } from "@/components/StatusBadge";
import { Card, CardContent } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { timeAgo } from "@/time";

type Detail = components["schemas"]["AgentTicketDetail"];

const handover: Record<string, string> = {
  AgentReplied: "an Agent replied",
  Assigned: "the Ticket was assigned",
  CustomerAskedForHuman: "the Customer asked for a person",
  NotAnswerable: "no confident answer in the Public Articles",
  ReplyLimit: "it reached its reply limit",
  Escalated: "the Ticket is urgent or the Customer is unhappy",
};

// Staff only: the Customer API never returns it.
export function TicketSummary({
  draft,
  messages,
}: {
  draft: NonNullable<Detail["draft"]>;
  messages: Detail["messages"];
}) {
  const replies = messages.filter((m) => m.kind === "Reply");
  const n = replies.findIndex((m) => m.id === draft.forMessageId) + 1;
  return (
    <section aria-label="AI summary" className="border border-ink/30 p-3">
      <h2 className="text-sm font-medium">
        AI summary, as of Reply {n}
        {n < replies.length && " (newer Replies since)"}
      </h2>
      <p className="mt-1 text-sm whitespace-pre-wrap">{draft.summary}</p>
    </section>
  );
}

export default function AgentTicketPage() {
  const { id } = useParams();
  const [params] = useSearchParams();
  const back = `/queue?${new URLSearchParams(
    ["status", "assignee", "category"].flatMap((k) =>
      params.get(k) ? [[k, params.get(k)!]] : []
    )
  )}`;

  const ticket = useQuery({
    queryKey: ["queue", "ticket", id],
    queryFn: async () => {
      const { data, response } = await api.GET("/api/agent/tickets/{id}", {
        params: { path: { id: Number(id) } },
      });
      if (response.status === 404) return null;
      if (!data) throw new Error("Could not load Ticket");
      return data;
    },
    retry: false,
  });

  const backLink = (
    <Link to={back} className="text-sm underline">
      ← Back to Queue
    </Link>
  );
  if (ticket.isPending) return <Skeleton className="h-40 w-full" />;
  if (ticket.isError) return <p role="alert">Could not load Ticket.</p>;
  if (!ticket.data)
    return (
      <div className="flex flex-col gap-2">
        <p>Ticket not found.</p>
        {backLink}
      </div>
    );

  const t = ticket.data;
  return (
    <div className="flex flex-col gap-4">
      {backLink}
      <header className="flex flex-col gap-1 border-b border-ink pb-3">
        <div className="flex items-center justify-between gap-3">
          <Serial id={t.id} />
          <StatusBadge status={t.status} />
        </div>
        <h1 className="text-xl font-semibold wrap-anywhere">{t.subject}</h1>
        <p className="text-sm text-muted-foreground">
          {t.customer.displayName} ({t.customer.email}) · raised{" "}
          {timeAgo(t.createdAt)}
        </p>
      </header>
      <div className="grid grid-cols-12 items-start gap-4">
        {/* Everything on carbon yellow is staff-only. */}
        <aside
          aria-label="Staff only"
          className="col-span-12 flex flex-col gap-3 bg-carbon p-3 lg:order-last lg:col-span-4"
        >
          <AssigneePicker
            ticketId={Number(t.id)}
            assignee={t.assignee ?? null}
          />
          <TriagePanel ticketId={Number(t.id)} triage={t.triage} />
          {t.assistantStoppedReason && (
            <p className="text-sm">
              AI handed over: {handover[t.assistantStoppedReason]}.
            </p>
          )}
          {t.draft?.summary && (
            <TicketSummary draft={t.draft} messages={t.messages} />
          )}
        </aside>
        <div className="col-span-12 flex min-w-0 flex-col gap-3 lg:col-span-8">
          {t.messages.map((m) => (
            <Card
              key={m.id}
              className={
                m.kind === "InternalNote"
                  ? "border-ink/30 bg-carbon"
                  : m.authorIsCustomer
                    ? ""
                    : "bg-secondary"
              }
            >
              <CardContent>
                <p className="text-sm text-muted-foreground">
                  {m.authorDisplayName}
                  {m.authorIsCustomer
                    ? " (Customer)"
                    : m.authorIsAssistant
                      ? " (AI assistant, AI-written)"
                      : " (Agent)"}
                  {m.kind === "InternalNote" && (
                    <strong className="ml-2 font-medium text-ink">
                      Internal
                    </strong>
                  )}{" "}
                  · {timeAgo(m.createdAt)}
                </p>
                {/* Plain text only, never HTML. */}
                <p className="mt-1 wrap-anywhere whitespace-pre-wrap">
                  {m.body}
                </p>
              </CardContent>
            </Card>
          ))}
          <AgentComposer
            ticketId={Number(t.id)}
            draft={t.draft}
            latestCustomerMessageId={Number(
              t.messages.findLast((m) => m.authorIsCustomer)?.id
            )}
          />
        </div>
      </div>
    </div>
  );
}

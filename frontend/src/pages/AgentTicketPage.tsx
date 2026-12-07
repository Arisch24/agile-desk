import { useQuery } from "@tanstack/react-query";
import { Link, useParams, useSearchParams } from "react-router";
import { api } from "@/api/client";
import { TriagePanel } from "@/components/TriagePanel";
import { AssigneePicker } from "@/components/AssigneePicker";
import { AgentComposer } from "@/components/AgentComposer";
import { StatusBadge } from "@/components/StatusBadge";
import { Card, CardContent } from "@/components/ui/card";
import { timeAgo } from "@/time";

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
  if (ticket.isPending) return <p>Loading…</p>;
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
      <div className="flex items-center justify-between gap-3">
        <h1 className="text-xl font-semibold">
          #{t.id} {t.subject}
        </h1>
        <StatusBadge status={t.status} />
      </div>
      <p className="text-sm text-neutral-500">
        {t.customer.displayName} ({t.customer.email}) · raised{" "}
        {timeAgo(t.createdAt)}
      </p>
      <AssigneePicker ticketId={Number(t.id)} assignee={t.assignee ?? null} />
      <TriagePanel ticketId={Number(t.id)} triage={t.triage} />
      {t.messages.map((m) => (
        <Card
          key={m.id}
          className={
            m.kind === "InternalNote"
              ? "bg-amber-50 dark:bg-amber-950/30"
              : m.authorIsCustomer
                ? ""
                : "bg-neutral-100 dark:bg-neutral-800"
          }
        >
          <CardContent>
            <p className="text-sm text-neutral-500">
              {m.authorDisplayName}
              {m.authorIsCustomer ? " (Customer)" : " (Agent)"}
              {m.kind === "InternalNote" && (
                <strong className="ml-2 font-medium">Internal</strong>
              )}{" "}
              · {timeAgo(m.createdAt)}
            </p>
            {/* Plain text only, never HTML. */}
            <p className="mt-1 whitespace-pre-wrap">{m.body}</p>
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
  );
}

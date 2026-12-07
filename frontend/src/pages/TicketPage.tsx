import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link, useParams } from "react-router";
import { api } from "@/api/client";
import { errorMessages } from "@/auth";
import { FormErrors } from "@/components/AuthCard";
import { Serial } from "@/components/Serial";
import { StatusBadge } from "@/components/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Textarea } from "@/components/ui/textarea";
import { timeAgo } from "@/time";

function CustomerComposer({
  ticketId,
  resolved,
}: {
  ticketId: number;
  resolved: boolean;
}) {
  const queryClient = useQueryClient();
  const [body, setBody] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [pending, setPending] = useState(false);
  const path = { id: ticketId };

  async function run(
    action: () => Promise<{ error?: unknown; response: Response }>
  ) {
    setPending(true);
    setErrors([]);
    const { error, response } = await action();
    setPending(false);
    if (!response.ok) return setErrors(errorMessages(error));
    setBody("");
    await queryClient.invalidateQueries({ queryKey: ["tickets"] });
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    return run(() =>
      api.POST("/api/tickets/{id}/messages", {
        params: { path },
        body: { body },
      })
    );
  }

  return (
    <form onSubmit={submit} className="flex flex-col gap-3">
      <Textarea
        aria-label="Reply"
        placeholder={
          resolved ? "Replying reopens this Ticket." : "Write a reply…"
        }
        value={body}
        onChange={(e) => setBody(e.target.value)}
        maxLength={5000}
        rows={4}
        required
      />
      <FormErrors errors={errors} />
      <div className="flex gap-2">
        <Button type="submit" disabled={pending}>
          Reply
        </Button>
        {!resolved && (
          <Button
            type="button"
            variant="outline"
            disabled={pending}
            onClick={() =>
              run(() =>
                api.POST("/api/tickets/{id}/resolve", { params: { path } })
              )
            }
          >
            Mark resolved
          </Button>
        )}
      </div>
    </form>
  );
}

function TalkToAPerson({ ticketId }: { ticketId: number }) {
  const queryClient = useQueryClient();
  const [errors, setErrors] = useState<string[]>([]);
  const [pending, setPending] = useState(false);

  async function ask() {
    setPending(true);
    setErrors([]);
    const { error, response } = await api.POST("/api/tickets/{id}/human", {
      params: { path: { id: ticketId } },
    });
    setPending(false);
    if (!response.ok) return setErrors(errorMessages(error));
    await queryClient.invalidateQueries({ queryKey: ["tickets"] });
  }

  return (
    <div className="flex flex-col items-start gap-2">
      <p className="text-sm text-muted-foreground">
        An AI assistant answered. Not what you needed?
      </p>
      <Button variant="outline" disabled={pending} onClick={ask}>
        Talk to a person
      </Button>
      <FormErrors errors={errors} />
    </div>
  );
}

export default function TicketPage() {
  const { id } = useParams();
  const ticket = useQuery({
    queryKey: ["tickets", id],
    queryFn: async () => {
      const { data, response } = await api.GET("/api/tickets/{id}", {
        params: { path: { id: Number(id) } },
      });
      if (response.status === 404) return null;
      if (!data) throw new Error("Could not load Ticket");
      return data;
    },
    retry: false,
  });

  if (ticket.isPending) return <p>Loading…</p>;
  if (ticket.isError) return <p role="alert">Could not load Ticket.</p>;
  if (!ticket.data)
    return (
      <p>
        Ticket not found.{" "}
        <Link to="/tickets" className="underline">
          Back to My Tickets
        </Link>
      </p>
    );

  return (
    <div className="flex flex-col gap-4">
      <header className="flex flex-col gap-1 border-b border-ink pb-3">
        <div className="flex items-center justify-between gap-3">
          <Serial id={ticket.data.id} />
          <StatusBadge status={ticket.data.status} />
        </div>
        <h1 className="text-xl font-semibold wrap-anywhere">
          {ticket.data.subject}
        </h1>
      </header>
      {ticket.data.assigneeDisplayName && (
        <p className="text-sm text-muted-foreground">
          {ticket.data.assigneeDisplayName} is handling this.
        </p>
      )}
      {ticket.data.messages.map((m) => (
        <Card key={m.id}>
          <CardContent>
            <p className="text-sm text-muted-foreground">
              {m.authorDisplayName}
              {m.authorIsCustomer
                ? ""
                : m.authorIsAssistant
                  ? " (AI assistant, AI-written)"
                  : " (support)"}{" "}
              · {timeAgo(m.createdAt)}
            </p>
            {/* Plain text only, never HTML. */}
            <p className="mt-1 wrap-anywhere whitespace-pre-wrap">{m.body}</p>
          </CardContent>
        </Card>
      ))}
      {ticket.data.canAskForHuman && (
        <TalkToAPerson ticketId={Number(ticket.data.id)} />
      )}
      <CustomerComposer
        ticketId={Number(ticket.data.id)}
        resolved={ticket.data.status === "Resolved"}
      />
    </div>
  );
}

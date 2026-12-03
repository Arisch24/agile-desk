import { useQuery } from "@tanstack/react-query";
import { Link, useParams } from "react-router";
import { api } from "@/api/client";
import { StatusBadge } from "@/components/StatusBadge";
import { Card, CardContent } from "@/components/ui/card";
import { timeAgo } from "@/time";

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
      <div className="flex items-center justify-between gap-3">
        <h1 className="text-xl font-semibold">
          #{ticket.data.id} {ticket.data.subject}
        </h1>
        <StatusBadge status={ticket.data.status} />
      </div>
      {ticket.data.messages.map((m) => (
        <Card key={m.id}>
          <CardContent>
            <p className="text-sm text-neutral-500">
              {m.authorDisplayName}
              {m.authorIsCustomer ? "" : " (support)"} · {timeAgo(m.createdAt)}
            </p>
            {/* Plain text only, never HTML. */}
            <p className="mt-1 whitespace-pre-wrap">{m.body}</p>
          </CardContent>
        </Card>
      ))}
    </div>
  );
}

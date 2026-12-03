import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { api } from "@/api/client";
import { StatusBadge } from "@/components/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { timeAgo } from "@/time";

export default function MyTickets() {
  const tickets = useQuery({
    queryKey: ["tickets", "mine"],
    queryFn: async () => {
      const { data } = await api.GET("/api/tickets/mine");
      if (!data) throw new Error("Could not load Tickets");
      return data;
    },
  });

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center justify-between">
        <h1 className="text-xl font-semibold">My Tickets</h1>
        <Button render={<Link to="/tickets/new" />} nativeButton={false}>
          New Ticket
        </Button>
      </div>
      {tickets.isPending && <p>Loading…</p>}
      {tickets.isError && <p role="alert">Could not load Tickets.</p>}
      {tickets.data?.length === 0 && (
        <p className="text-neutral-500">No Tickets yet.</p>
      )}
      {tickets.data?.map((t) => (
        <Link key={t.id} to={`/tickets/${t.id}`}>
          <Card>
            <CardContent className="flex items-center justify-between gap-3">
              <div>
                <p className="font-medium">
                  #{t.id} {t.subject}
                </p>
                <p className="text-sm text-neutral-500">
                  Updated {timeAgo(t.updatedAt)}
                </p>
              </div>
              <StatusBadge status={t.status} />
            </CardContent>
          </Card>
        </Link>
      ))}
    </div>
  );
}

import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router";
import { api } from "@/api/client";
import { Serial } from "@/components/Serial";
import { StatusBadge } from "@/components/StatusBadge";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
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
      {tickets.isPending && <Skeleton className="h-16 w-full" />}
      {tickets.isError && <p role="alert">Could not load Tickets.</p>}
      {tickets.data?.length === 0 && (
        <div className="border border-dashed p-6 text-center">
          <p className="font-medium">No Tickets yet.</p>
          <p className="text-sm text-muted-foreground">
            Raise one with New Ticket and follow the replies here.
          </p>
        </div>
      )}
      <ul className="flex flex-col gap-2">
        {tickets.data?.map((t) => (
          <li key={t.id}>
            <Link
              to={`/tickets/${t.id}`}
              className="grid items-center gap-x-4 gap-y-1 border bg-card p-3 outline-offset-2 transition-[translate,box-shadow] duration-150 hover:-translate-y-px hover:shadow-md focus-visible:outline-2 focus-visible:outline-ring sm:grid-cols-[4rem_1fr_auto]"
            >
              <Serial id={t.id} />
              <div className="min-w-0">
                <p className="truncate font-medium">{t.subject}</p>
                <p className="text-sm text-muted-foreground tabular-nums">
                  Updated {timeAgo(t.updatedAt)}
                </p>
              </div>
              <StatusBadge status={t.status} />
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}

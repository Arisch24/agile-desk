import { useQuery } from "@tanstack/react-query";
import { Link, useSearchParams } from "react-router";
import { api } from "@/api/client";
import { StatusBadge } from "@/components/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { timeAgo } from "@/time";

const filters = ["Open", "Pending", "Resolved", "All"] as const;
type Filter = (typeof filters)[number];

export default function Queue() {
  const [params, setParams] = useSearchParams();
  const requested = params.get("status");
  const status: Filter = filters.find((f) => f === requested) ?? "Open";

  const queue = useQuery({
    queryKey: ["queue", status],
    queryFn: async () => {
      const { data } = await api.GET("/api/agent/tickets", {
        params: { query: { status } },
      });
      if (!data) throw new Error("Could not load the Queue");
      return data;
    },
  });

  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-xl font-semibold">Queue</h1>
      <div className="flex gap-2" role="group" aria-label="Status filter">
        {filters.map((f) => (
          <Button
            key={f}
            variant={f === status ? "default" : "outline"}
            size="sm"
            aria-pressed={f === status}
            onClick={() => setParams({ status: f })}
          >
            {f}
          </Button>
        ))}
      </div>
      {queue.isPending && <p>Loading…</p>}
      {queue.isError && <p role="alert">Could not load the Queue.</p>}
      {queue.data?.length === 0 && (
        <p className="text-neutral-500">
          {status === "All" ? "No Tickets" : `No ${status} Tickets`}
        </p>
      )}
      {queue.data?.map((t) => (
        <Link key={t.id} to={`/queue/${t.id}?status=${status}`}>
          <Card>
            <CardContent className="flex items-center justify-between gap-3">
              <div>
                <p className="font-medium">
                  #{t.id} {t.subject}
                </p>
                <p className="text-sm text-neutral-500">
                  {t.customerDisplayName} · {timeAgo(t.createdAt)}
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

import { useQuery } from "@tanstack/react-query";
import { Link, useSearchParams } from "react-router";
import { api } from "@/api/client";
import { StatusBadge } from "@/components/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { timeAgo } from "@/time";

const filters = ["Open", "Pending", "Resolved", "All"] as const;
type Filter = (typeof filters)[number];
const assignees = ["all", "mine", "unassigned"] as const;
const assigneeLabel = { all: "All", mine: "Mine", unassigned: "Unassigned" };

export default function Queue() {
  const [params, setParams] = useSearchParams();
  const requested = params.get("status");
  const status: Filter = filters.find((f) => f === requested) ?? "Open";
  const assignee = assignees.find((a) => a === params.get("assignee")) ?? "all";

  const queue = useQuery({
    queryKey: ["queue", status, assignee],
    queryFn: async () => {
      const { data } = await api.GET("/api/agent/tickets", {
        params: { query: { status, assignee } },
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
            onClick={() => setParams({ status: f, assignee })}
          >
            {f}
          </Button>
        ))}
      </div>
      <div className="flex gap-2" role="group" aria-label="Assignee filter">
        {assignees.map((a) => (
          <Button
            key={a}
            variant={a === assignee ? "default" : "outline"}
            size="sm"
            aria-pressed={a === assignee}
            onClick={() => setParams({ status, assignee: a })}
          >
            {assigneeLabel[a]}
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
        <Link
          key={t.id}
          to={`/queue/${t.id}?status=${status}&assignee=${assignee}`}
        >
          <Card>
            <CardContent className="flex items-center justify-between gap-3">
              <div>
                <p className="font-medium">
                  #{t.id} {t.subject}
                </p>
                <p className="text-sm text-neutral-500">
                  {t.customerDisplayName} · {timeAgo(t.createdAt)} ·{" "}
                  {t.assigneeDisplayName ?? "Unassigned"}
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

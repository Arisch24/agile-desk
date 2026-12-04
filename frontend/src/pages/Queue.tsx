import { useQuery } from "@tanstack/react-query";
import { Link, useSearchParams } from "react-router";
import { api } from "@/api/client";
import { TriageBadges, categoryLabel } from "@/components/triage";
import { StatusBadge } from "@/components/StatusBadge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { timeAgo } from "@/time";

const filters = ["Open", "Pending", "Resolved", "All"] as const;
type Filter = (typeof filters)[number];
const assignees = ["all", "mine", "unassigned"] as const;
const categories = [
  "Billing",
  "Technical",
  "Account",
  "FeatureRequest",
  "Other",
  "Untriaged",
] as const;
const assigneeLabel = { all: "All", mine: "Mine", unassigned: "Unassigned" };

// Drops unset values so the URL only carries active filters.
const keep = (p: Record<string, string | undefined>) =>
  Object.fromEntries(Object.entries(p).filter(([, v]) => v)) as Record<
    string,
    string
  >;

export default function Queue() {
  const [params, setParams] = useSearchParams();
  const requested = params.get("status");
  const status: Filter = filters.find((f) => f === requested) ?? "Open";
  const category = categories.find((c) => c === params.get("category"));
  const assignee = assignees.find((a) => a === params.get("assignee")) ?? "all";

  const queue = useQuery({
    queryKey: ["queue", status, assignee, category],
    queryFn: async () => {
      const { data } = await api.GET("/api/agent/tickets", {
        params: { query: { status, assignee, category } },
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
            onClick={() => setParams(keep({ status: f, assignee, category }))}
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
            onClick={() => setParams(keep({ status, assignee: a, category }))}
          >
            {assigneeLabel[a]}
          </Button>
        ))}
      </div>
      <div className="flex items-center gap-2 text-sm">
        <label htmlFor="category">Category</label>
        <select
          id="category"
          className="h-8 rounded-lg border border-input bg-transparent px-2"
          value={category ?? ""}
          onChange={(e) =>
            setParams(
              keep({ status, assignee, category: e.target.value || undefined })
            )
          }
        >
          <option value="">All</option>
          {categories.map((c) => (
            <option key={c} value={c}>
              {categoryLabel(c)}
            </option>
          ))}
        </select>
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
          to={`/queue/${t.id}?${new URLSearchParams(keep({ status, assignee, category }))}`}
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
              <div className="flex flex-col items-end gap-1">
                <StatusBadge status={t.status} />
                <TriageBadges triage={t.triage} />
              </div>
            </CardContent>
          </Card>
        </Link>
      ))}
    </div>
  );
}

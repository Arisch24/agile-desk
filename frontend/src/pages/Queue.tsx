import { useQuery } from "@tanstack/react-query";
import { Link, useSearchParams } from "react-router";
import { api } from "@/api/client";
import { TriageBadges, categoryLabel } from "@/components/triage";
import { Serial } from "@/components/Serial";
import { StatusBadge } from "@/components/StatusBadge";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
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

  // Counts per Status under the same Assignee and Category filters.
  // shortcut: counts the unpaged list; give the API a count endpoint when the Queue gets paged.
  const everything = useQuery({
    queryKey: ["queue", "All", assignee, category],
    queryFn: async () => {
      const { data } = await api.GET("/api/agent/tickets", {
        params: { query: { status: "All", assignee, category } },
      });
      if (!data) throw new Error("Could not load the Queue");
      return data;
    },
  });
  const count = (f: Filter) =>
    everything.data?.filter((t) => f === "All" || t.status === f).length;

  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-xl font-semibold">Queue</h1>
      <div
        className="flex flex-wrap gap-2"
        role="group"
        aria-label="Status filter"
      >
        {filters.map((f) => (
          <Button
            key={f}
            variant={f === status ? "default" : "outline"}
            size="sm"
            aria-pressed={f === status}
            onClick={() => setParams(keep({ status: f, assignee, category }))}
          >
            {f}
            {/* Hidden from the name so the button still reads as its Status. */}
            <span aria-hidden className="ml-2 min-w-4 text-right tabular-nums">
              {count(f)}
            </span>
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
          className="h-8 border border-input bg-card px-2"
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
      {queue.isPending && (
        <div aria-label="Loading the Queue" role="status">
          {[0, 1, 2].map((i) => (
            <Skeleton key={i} className="mb-2 h-16 w-full" />
          ))}
        </div>
      )}
      {queue.isError && <p role="alert">Could not load the Queue.</p>}
      {queue.data?.length === 0 && (
        <div className="border border-dashed p-6 text-center">
          <p className="font-medium">
            {status === "All" ? "No Tickets" : `No ${status} Tickets`}
          </p>
          <p className="text-sm text-muted-foreground">
            Change the Status, Assignee or Category above to see others.
          </p>
        </div>
      )}
      <ul className="flex flex-col gap-2">
        {queue.data?.map((t) => (
          <li key={t.id}>
            <Link
              to={`/queue/${t.id}?${new URLSearchParams(keep({ status, assignee, category }))}`}
              className="grid gap-x-4 gap-y-2 border bg-card p-3 outline-offset-2 transition-[translate,box-shadow] duration-150 hover:-translate-y-px hover:shadow-md focus-visible:-translate-y-px focus-visible:shadow-md focus-visible:outline-2 focus-visible:outline-ring sm:grid-cols-12"
            >
              <span className="sm:col-span-2 lg:col-span-1">
                <Serial id={t.id} />
              </span>
              <div className="min-w-0 sm:col-span-7 lg:col-span-8">
                <p className="truncate font-medium">{t.subject}</p>
                <p className="text-sm text-muted-foreground tabular-nums">
                  {t.customerDisplayName} · {timeAgo(t.createdAt)} ·{" "}
                  {t.assigneeDisplayName ?? "Unassigned"}
                </p>
              </div>
              <div className="flex flex-col items-start gap-1 sm:col-span-3 sm:items-end">
                <StatusBadge status={t.status} />
                {/* Triage is staff-only, so it sits on carbon yellow. */}
                <div className="bg-carbon p-1">
                  <TriageBadges triage={t.triage} />
                </div>
              </div>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}

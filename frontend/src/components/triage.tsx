import type { components } from "@/api/schema";
import { Badge } from "@/components/ui/badge";

type Triage = components["schemas"]["TriageInfo"];

export const categoryLabel = (c: string) =>
  c === "FeatureRequest" ? "Feature Request" : c;

const priorityVariant = {
  Low: "outline",
  Normal: "secondary",
  High: "default",
  Urgent: "destructive",
} as const;

// Compact scan row for the Queue. Unset fields show as "Untriaged" once, not three blanks.
export function TriageBadges({ triage }: { triage: Triage }) {
  const { category, priority, sentiment } = triage;
  if (!category && !priority && !sentiment)
    return <Badge variant="outline">Untriaged</Badge>;
  return (
    <div className="flex flex-wrap gap-1">
      {priority && (
        <Badge variant={priorityVariant[priority]}>{priority}</Badge>
      )}
      {category && <Badge variant="secondary">{categoryLabel(category)}</Badge>}
      {sentiment && <Badge variant="outline">{sentiment}</Badge>}
    </div>
  );
}

import type { components } from "@/api/schema";
import { categoryLabel } from "@/components/triage";
import { Card, CardContent } from "@/components/ui/card";

type Triage = components["schemas"]["TriageInfo"];

export function TriagePanel({ triage }: { triage: Triage }) {
  const rows: [string, string | null | undefined, string | null | undefined][] =
    [
      [
        "Category",
        triage.category && categoryLabel(triage.category),
        triage.categorySource,
      ],
      ["Priority", triage.priority, triage.prioritySource],
      ["Sentiment", triage.sentiment, triage.sentimentSource],
    ];
  return (
    <Card>
      <CardContent className="flex flex-col gap-2 text-sm">
        <p className="font-medium">Triage</p>
        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1">
          {rows.map(([label, value, source]) => (
            <div key={label} className="contents">
              <dt className="text-neutral-500">{label}</dt>
              <dd>
                {value ?? "Untriaged"}
                {value && source && (
                  <span className="ml-2 text-xs text-neutral-500">
                    {source}
                  </span>
                )}
              </dd>
            </div>
          ))}
        </dl>
        {triage.rationale && (
          <p className="text-neutral-500">AI rationale: {triage.rationale}</p>
        )}
      </CardContent>
    </Card>
  );
}

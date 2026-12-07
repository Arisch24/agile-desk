import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { api } from "@/api/client";
import { errorMessages } from "@/auth";
import { FormErrors } from "@/components/AuthCard";
import { categoryLabel } from "@/components/triage";
import { Card, CardContent } from "@/components/ui/card";

type Field = "category" | "priority" | "sentiment";

const fields: { key: Field; label: string; options: string[] }[] = [
  {
    key: "category",
    label: "Category",
    options: ["Billing", "Technical", "Account", "FeatureRequest", "Other"],
  },
  {
    key: "priority",
    label: "Priority",
    options: ["Low", "Normal", "High", "Urgent"],
  },
  {
    key: "sentiment",
    label: "Sentiment",
    options: ["Positive", "Neutral", "Negative"],
  },
];

type Triage = {
  category?: string | null;
  priority?: string | null;
  sentiment?: string | null;
  categorySource?: string | null;
  prioritySource?: string | null;
  sentimentSource?: string | null;
  rationale?: string | null;
};

export function TriagePanel({
  ticketId,
  triage,
}: {
  ticketId: number;
  triage: Triage;
}) {
  const queryClient = useQueryClient();
  const [errors, setErrors] = useState<string[]>([]);

  async function change(field: Field, value: string) {
    setErrors([]);
    const { error, response } = await api.PATCH(
      "/api/agent/tickets/{id}/triage",
      { params: { path: { id: ticketId } }, body: { [field]: value } }
    );
    if (!response.ok) return setErrors(errorMessages(error));
    await queryClient.invalidateQueries({ queryKey: ["queue"] });
  }

  return (
    <Card>
      <CardContent className="flex flex-col gap-2 text-sm">
        <p className="font-medium">Triage</p>
        <div className="grid grid-cols-[auto_1fr_auto] items-center gap-x-4 gap-y-2">
          {fields.map(({ key, label, options }) => {
            const source = triage[`${key}Source` as keyof Triage];
            return (
              <div key={key} className="contents">
                <label
                  htmlFor={`triage-${key}`}
                  className="text-muted-foreground"
                >
                  {label}
                </label>
                <select
                  id={`triage-${key}`}
                  className="h-8 min-w-0 border border-input bg-card px-2"
                  value={triage[key] ?? ""}
                  onChange={(e) => change(key, e.target.value)}
                >
                  {!triage[key] && <option value="">Untriaged</option>}
                  {options.map((o) => (
                    <option key={o} value={o}>
                      {categoryLabel(o)}
                    </option>
                  ))}
                </select>
                <span
                  className="text-xs text-muted-foreground"
                  data-testid={`source-${key}`}
                >
                  {source ?? ""}
                </span>
              </div>
            );
          })}
        </div>
        <FormErrors errors={errors} />
        {triage.rationale && (
          <p className="text-muted-foreground">
            AI rationale: {triage.rationale}
          </p>
        )}
      </CardContent>
    </Card>
  );
}

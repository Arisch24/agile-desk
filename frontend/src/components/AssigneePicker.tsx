import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { api } from "@/api/client";
import { errorMessages, useMe } from "@/auth";
import { FormErrors } from "@/components/AuthCard";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";

export function AssigneePicker({
  ticketId,
  assignee,
}: {
  ticketId: number;
  assignee: { id: string; displayName: string } | null;
}) {
  const me = useMe();
  const queryClient = useQueryClient();
  const [errors, setErrors] = useState<string[]>([]);
  const staff = useQuery({
    queryKey: ["staff"],
    queryFn: async () => {
      const { data } = await api.GET("/api/agent/staff");
      if (!data) throw new Error("Could not load staff");
      return data;
    },
  });

  async function assign(agentId: string | null) {
    setErrors([]);
    const { error, response } = await api.PUT(
      "/api/agent/tickets/{id}/assignee",
      { params: { path: { id: ticketId } }, body: { agentId } }
    );
    if (!response.ok) return setErrors(errorMessages(error));
    await queryClient.invalidateQueries({ queryKey: ["queue"] });
  }

  const mine = me.data?.id;
  return (
    <div className="flex flex-col gap-2">
      <div className="flex flex-wrap items-center gap-2">
        <Label htmlFor="assignee">Assignee</Label>
        <select
          id="assignee"
          className="h-8 rounded-lg border border-input bg-transparent px-2 text-sm"
          value={assignee?.id ?? ""}
          onChange={(e) => assign(e.target.value || null)}
        >
          <option value="">Unassigned</option>
          {staff.data?.map((s) => (
            <option key={s.id} value={s.id}>
              {s.displayName}
            </option>
          ))}
        </select>
        {mine && assignee?.id !== mine && (
          <Button size="sm" variant="outline" onClick={() => assign(mine)}>
            Take
          </Button>
        )}
        {assignee && (
          <Button size="sm" variant="ghost" onClick={() => assign(null)}>
            Unassign
          </Button>
        )}
      </div>
      <FormErrors errors={errors} />
    </div>
  );
}

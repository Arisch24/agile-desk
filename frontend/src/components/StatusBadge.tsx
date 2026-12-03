import { Badge } from "@/components/ui/badge";
import type { components } from "@/api/schema";

type Status = components["schemas"]["TicketStatus"];

const variant: Record<Status, "default" | "secondary" | "outline"> = {
  Open: "default",
  Pending: "secondary",
  Resolved: "outline",
};

export function StatusBadge({ status }: { status: Status }) {
  return <Badge variant={variant[status]}>{status}</Badge>;
}

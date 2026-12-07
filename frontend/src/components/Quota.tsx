import { useQuery } from "@tanstack/react-query";
import { api } from "@/api/client";

// What's left of today's limit: Tickets for a Customer, Suggested Replies for staff.
export function Quota({ noun }: { noun: "Tickets" | "suggestions" }) {
  const quota = useQuery({
    // Under "tickets" so raising a Ticket refreshes it.
    queryKey: ["tickets", "quota"],
    queryFn: async () => {
      const { data } = await api.GET("/api/quota");
      if (!data) throw new Error("Could not load the daily limit");
      return data;
    },
  });
  if (!quota.data) return null;
  return (
    <p className="ml-auto text-right text-sm text-muted-foreground tabular-nums">
      {quota.data.remaining} of {quota.data.limit} {noun} left today
    </p>
  );
}

import { HubConnectionBuilder } from "@microsoft/signalr";
import { useQueryClient } from "@tanstack/react-query";
import { useEffect } from "react";

// One connection per logged-in session. Events carry only an id, so any event just refetches what's on screen.
export function useLiveUpdates(enabled: boolean) {
  const queryClient = useQueryClient();
  useEffect(() => {
    if (!enabled) return;
    const refresh = () => {
      void queryClient.invalidateQueries({ queryKey: ["queue"] });
      void queryClient.invalidateQueries({ queryKey: ["tickets"] });
    };
    const hub = new HubConnectionBuilder()
      .withUrl("/hubs/tickets")
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .build();
    hub.on("ticketChanged", refresh);
    hub.onreconnected(refresh); // catch up on anything missed while offline
    hub.start().catch(() => {}); // shortcut: no retry after a failed first connect; a reload retries
    return () => void hub.stop();
  }, [enabled, queryClient]);
}

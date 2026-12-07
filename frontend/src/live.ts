import { HubConnectionBuilder } from "@microsoft/signalr";
import { useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";

export type LiveState = "connected" | "reconnecting" | "offline";

// One connection per logged-in session. Events carry only an id, so any event just refetches what's on screen.
export function useLiveUpdates(enabled: boolean): LiveState | undefined {
  const queryClient = useQueryClient();
  const [state, setState] = useState<LiveState>();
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
    hub.onreconnecting(() => setState("reconnecting"));
    hub.onreconnected(() => {
      setState("connected");
      refresh(); // catch up on anything missed while offline
    });
    hub.onclose(() => setState("offline"));
    // shortcut: no retry after a failed first connect; a reload retries
    hub.start().then(
      () => setState("connected"),
      () => setState("offline")
    );
    return () => void hub.stop();
  }, [enabled, queryClient]);
  return enabled ? state : undefined;
}

import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, expect, test } from "vitest";
import { TicketSummary } from "./pages/AgentTicketPage";

afterEach(cleanup);

const reply = (id: number) => ({
  id,
  authorDisplayName: "Pat",
  authorIsCustomer: true,
  authorIsAssistant: false,
  kind: "Reply" as const,
  body: "x",
  createdAt: "2026-12-07T00:00:00Z",
});

test("the summary says which Reply it covers and when it is behind", () => {
  render(
    <TicketSummary
      draft={{
        status: "Ready",
        body: "d",
        sources: [],
        reason: null,
        forMessageId: 2,
        createdAt: "2026-12-07T00:00:00Z",
        summary: "Wants a refund.",
      }}
      messages={[reply(1), reply(2), reply(3)]}
    />
  );

  expect(screen.getByRole("heading").textContent).toBe(
    "AI summary, as of Reply 2 (newer Replies since)"
  );
  expect(screen.getByText("Wants a refund.")).toBeTruthy();
});

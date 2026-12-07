import { cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { Route, Routes } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import TicketPage from "./pages/TicketPage";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

test("an AI Reply is labelled and Talk to a person calls the endpoint", async () => {
  const human = vi.fn(() => Response.json({}));
  stubApi({
    "GET /api/tickets/4": () =>
      Response.json({
        id: 4,
        subject: "Refunds",
        status: "Pending",
        createdAt: "2026-12-07T00:00:00Z",
        assigneeDisplayName: null,
        canAskForHuman: true,
        messages: [
          {
            id: 1,
            authorDisplayName: "Agile Desk AI",
            authorIsCustomer: false,
            authorIsAssistant: true,
            body: "Five days.",
            createdAt: "2026-12-07T00:00:00Z",
          },
        ],
      }),
    "POST /api/tickets/4/human": human,
  });
  renderAt(
    <Routes>
      <Route path="/tickets/:id" element={<TicketPage />} />
    </Routes>,
    "/tickets/4"
  );

  expect(await screen.findByText(/AI assistant, AI-written/)).toBeTruthy();
  fireEvent.click(screen.getByRole("button", { name: "Talk to a person" }));

  await waitFor(() => expect(human).toHaveBeenCalled());
});

import { cleanup, fireEvent, screen } from "@testing-library/react";
import { Route, Routes } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import MyTickets from "./pages/MyTickets";
import NewTicket from "./pages/NewTicket";
import TicketPage from "./pages/TicketPage";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const now = new Date().toISOString();

test("My Tickets shows the empty state", async () => {
  stubApi({ "GET /api/tickets/mine": () => Response.json([]) });
  renderAt(<MyTickets />);
  expect(await screen.findByText("No Tickets yet.")).toBeTruthy();
});

test("My Tickets lists Tickets with their Status", async () => {
  stubApi({
    "GET /api/tickets/mine": () =>
      Response.json([
        {
          id: 7,
          subject: "Printer on fire",
          status: "Open",
          createdAt: now,
          updatedAt: now,
        },
      ]),
  });
  renderAt(<MyTickets />);
  expect(await screen.findByText("Printer on fire")).toBeTruthy();
  expect(screen.getByText("#0007")).toBeTruthy();
  expect(screen.getByText("Open")).toBeTruthy();
});

test("the new Ticket form shows the API's validation error", async () => {
  stubApi({
    "POST /api/tickets": () =>
      Response.json(
        {
          title: "Validation",
          status: 400,
          errors: { Subject: ["Subject is required."] },
        },
        { status: 400 }
      ),
  });
  renderAt(<NewTicket />);
  fireEvent.change(screen.getByLabelText("Subject"), {
    target: { value: "x" },
  });
  fireEvent.change(screen.getByLabelText("Message"), {
    target: { value: "y" },
  });
  fireEvent.click(screen.getByRole("button", { name: "Raise Ticket" }));
  expect(await screen.findByText("Subject is required.")).toBeTruthy();
});

function renderTicket() {
  renderAt(
    <Routes>
      <Route path="/tickets/:id" element={<TicketPage />} />
    </Routes>,
    "/tickets/7"
  );
}

test("a message body with markup renders as text", async () => {
  stubApi({
    "GET /api/tickets/7": () =>
      Response.json({
        id: 7,
        subject: "Hi",
        status: "Open",
        createdAt: now,
        messages: [
          {
            id: 1,
            authorDisplayName: "Pat",
            authorIsCustomer: true,
            body: "<script>alert(1)</script>",
            createdAt: now,
          },
        ],
      }),
  });
  renderTicket();
  expect(await screen.findByText("<script>alert(1)</script>")).toBeTruthy();
  expect(document.querySelector("script")).toBeNull();
});

test("a missing Ticket shows not found", async () => {
  stubApi({ "GET /api/tickets/7": () => new Response(null, { status: 404 }) });
  renderTicket();
  expect(await screen.findByText(/Ticket not found/)).toBeTruthy();
});

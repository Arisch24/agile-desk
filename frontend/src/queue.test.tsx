import { cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { Route, Routes, useLocation } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import AgentTicketPage from "./pages/AgentTicketPage";
import Queue from "./pages/Queue";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function Url() {
  const { search } = useLocation();
  return <p data-testid="search">{search}</p>;
}

test("clicking a Status filter updates ?status= and requests that Status", async () => {
  stubApi({ "GET /api/agent/tickets": () => Response.json([]) });
  renderAt(
    <>
      <Queue />
      <Url />
    </>,
    "/queue"
  );
  expect(await screen.findByText("No Open Tickets")).toBeTruthy();

  fireEvent.click(screen.getByRole("button", { name: "Pending" }));

  expect(await screen.findByText("No Pending Tickets")).toBeTruthy();
  expect(screen.getByTestId("search").textContent).toBe(
    "?status=Pending&assignee=all"
  );
  const urls = vi.mocked(fetch).mock.calls.map(([req]) => (req as Request).url);
  expect(
    urls.some((u) =>
      u.includes("/api/agent/tickets?status=Pending&assignee=all")
    )
  ).toBe(true);
});

test("Internal Note mode posts kind InternalNote and disables Send & resolve", async () => {
  let posted: unknown;
  stubApi({
    "GET /api/agent/tickets/7": () =>
      Response.json({
        id: 7,
        subject: "Hi",
        status: "Open",
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
        customer: { displayName: "Pat", email: "p@x.example" },
        triage: {},
        messages: [],
      }),
    "POST /api/agent/tickets/7/messages": () => {
      posted = true;
      return Response.json({});
    },
  });
  const fetchMock = globalThis.fetch as ReturnType<typeof vi.fn>;
  renderAt(
    <Routes>
      <Route path="/queue/:id" element={<AgentTicketPage />} />
    </Routes>,
    "/queue/7"
  );

  fireEvent.click(await screen.findByRole("button", { name: "Internal Note" }));
  fireEvent.change(screen.getByLabelText("Internal Note"), {
    target: { value: "careful" },
  });
  const resolve = screen.getByRole("button", { name: "Send & resolve" });
  expect((resolve as HTMLButtonElement).disabled).toBe(true);
  fireEvent.click(screen.getByRole("button", { name: "Add note" }));

  await waitFor(() => expect(posted).toBe(true));
  const req = fetchMock.mock.calls
    .map((c) => c[0] as Request)
    .find((r) => r.method === "POST")!;
  expect(await req.clone().json()).toMatchObject({
    body: "careful",
    kind: "InternalNote",
    resolve: false,
  });
});

test("an AI-set Triage field shows the AI tag, then Agent after it is changed", async () => {
  let source = "AI";
  stubApi({
    "GET /api/agent/tickets/7": () =>
      Response.json({
        id: 7,
        subject: "Hi",
        status: "Open",
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
        customer: { displayName: "Pat", email: "p@x.example" },
        triage: {
          category: "Billing",
          priority: source === "AI" ? "Urgent" : "Low",
          sentiment: "Neutral",
          categorySource: "AI",
          prioritySource: source,
          sentimentSource: "AI",
          rationale: "Charged twice.",
        },
        messages: [],
      }),
    "PATCH /api/agent/tickets/7/triage": () => {
      source = "Agent";
      return Response.json({});
    },
  });
  renderAt(
    <Routes>
      <Route path="/queue/:id" element={<AgentTicketPage />} />
    </Routes>,
    "/queue/7"
  );

  await waitFor(() =>
    expect(screen.getByTestId("source-priority").textContent).toBe("AI")
  );
  expect(screen.getByText(/Charged twice/)).toBeTruthy();
  fireEvent.change(screen.getByLabelText("Priority"), {
    target: { value: "Low" },
  });

  await waitFor(() =>
    expect(screen.getByTestId("source-priority").textContent).toBe("Agent")
  );
  expect(screen.getByTestId("source-category").textContent).toBe("AI");
});

test("Status filters show how many Tickets each holds", async () => {
  const ticket = (id: number, status: string) => ({
    id,
    subject: `T${id}`,
    status,
    customerDisplayName: "Pat",
    assigneeDisplayName: null,
    createdAt: new Date().toISOString(),
    triage: {},
  });
  stubApi({
    "GET /api/agent/tickets": () =>
      Response.json([ticket(1, "Open"), ticket(42, "Open")]),
  });
  renderAt(<Queue />, "/queue");

  expect(await screen.findByText("#0042")).toBeTruthy();
  await waitFor(() =>
    expect(screen.getByRole("button", { name: "Open" }).textContent).toBe(
      "Open2"
    )
  );
});

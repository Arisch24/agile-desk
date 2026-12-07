import { cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import { AgentComposer } from "./components/AgentComposer";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const suggestion = () =>
  Response.json({
    draft: "Refunds take five days.",
    sources: [{ articleId: 3, title: "Refunds and billing cycles" }],
  });

test("Suggest fills the box and lists sources, and nothing is sent until Send", async () => {
  const sent = vi.fn(() => Response.json({}));
  stubApi({
    "POST /api/agent/tickets/5/suggest-reply": suggestion,
    "POST /api/agent/tickets/5/messages": sent,
  });
  renderAt(<AgentComposer ticketId={5} />);

  fireEvent.click(screen.getByRole("button", { name: "Suggest reply" }));

  await waitFor(() =>
    expect((screen.getByLabelText("Reply") as HTMLTextAreaElement).value).toBe(
      "Refunds take five days."
    )
  );
  const link = screen.getByRole("link", { name: "Refunds and billing cycles" });
  expect(link.getAttribute("href")).toBe("/kb/3");
  expect(sent).not.toHaveBeenCalled();
});

test("an existing draft is only replaced after confirmation", async () => {
  stubApi({ "POST /api/agent/tickets/5/suggest-reply": suggestion });
  const confirm = vi.fn(() => false);
  vi.stubGlobal("confirm", confirm);
  renderAt(<AgentComposer ticketId={5} />);
  fireEvent.change(screen.getByLabelText("Reply"), {
    target: { value: "my own words" },
  });

  fireEvent.click(screen.getByRole("button", { name: "Suggest reply" }));

  await waitFor(() =>
    expect(confirm).toHaveBeenCalledWith("Replace your draft?")
  );
  expect((screen.getByLabelText("Reply") as HTMLTextAreaElement).value).toBe(
    "my own words"
  );
});

test("no matching Articles says so and leaves the box alone", async () => {
  stubApi({
    "POST /api/agent/tickets/5/suggest-reply": () =>
      Response.json({ draft: null, sources: [] }),
  });
  renderAt(<AgentComposer ticketId={5} />);

  fireEvent.click(screen.getByRole("button", { name: "Suggest reply" }));

  expect(await screen.findByText("No matching Articles found.")).toBeTruthy();
});

test("a 429 shows the server's message", async () => {
  stubApi({
    "POST /api/agent/tickets/5/suggest-reply": () =>
      Response.json(
        { detail: "You've reached today's limit of 20 suggestions." },
        { status: 429 }
      ),
  });
  renderAt(<AgentComposer ticketId={5} />);

  fireEvent.click(screen.getByRole("button", { name: "Suggest reply" }));

  expect((await screen.findByRole("alert")).textContent).toContain(
    "limit of 20"
  );
});

test("a stored draft is shown and only fills the box on Use draft", async () => {
  const sent = vi.fn(() => Response.json({}));
  stubApi({ "POST /api/agent/tickets/5/messages": sent });
  renderAt(
    <AgentComposer
      ticketId={5}
      latestCustomerMessageId={9}
      draft={{
        status: "Ready",
        body: "Stored draft text",
        sources: [{ articleId: 3, title: "Refunds" }],
        reason: null,
        forMessageId: 9,
        createdAt: "2026-12-07T00:00:00Z",
      }}
    />
  );
  const box = screen.getByLabelText("Reply") as HTMLTextAreaElement;
  expect(box.value).toBe("");

  fireEvent.click(screen.getByRole("button", { name: "Use draft" }));

  expect(box.value).toBe("Stored draft text");
  expect(screen.queryByText(/earlier message/)).toBeNull();
  expect(sent).not.toHaveBeenCalled();
});

test("a skipped draft says why", () => {
  stubApi({});
  renderAt(
    <AgentComposer
      ticketId={5}
      draft={{
        status: "Skipped",
        body: null,
        sources: [],
        reason: "Today's AI budget is used up.",
        forMessageId: 9,
        createdAt: "2026-12-07T00:00:00Z",
      }}
    />
  );

  expect(
    screen.getByText("No draft: Today's AI budget is used up.")
  ).toBeTruthy();
});

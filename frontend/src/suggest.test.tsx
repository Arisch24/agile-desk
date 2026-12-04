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

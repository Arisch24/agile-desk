import { cleanup, fireEvent, screen } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import Settings from "./pages/Settings";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const bot = (canChange: boolean) => () =>
  Response.json({ enabled: false, canChange });

const state = (source: string, last4: string | null) => ({
  source,
  last4,
  model: "gemini-3.5-flash-lite",
  updatedAt: null,
  updatedBy: null,
});

test("saving a key shows its last 4 and never echoes the key", async () => {
  stubApi({
    "GET /api/admin/settings/bot": bot(true),
    "GET /api/admin/settings/llm": () =>
      Response.json(state("Environment", "e1v0")),
    "PUT /api/admin/settings/llm": () =>
      Response.json(state("Database", "a1B2")),
  });
  renderAt(<Settings />);

  await screen.findByText("From the server environment");
  fireEvent.change(screen.getByLabelText("New API key"), {
    target: { value: "AIza-secret-a1B2" },
  });
  fireEvent.click(screen.getByRole("button", { name: "Test and save" }));

  expect(await screen.findByText("Saved in Settings")).toBeTruthy();
  expect(screen.getByText("Ends in …a1B2")).toBeTruthy();
  expect(screen.queryByText(/AIza-secret/)).toBeNull();
  expect((screen.getByLabelText("New API key") as HTMLInputElement).value).toBe(
    ""
  );
});

test("a key the provider rejects shows the reason and saves nothing", async () => {
  stubApi({
    "GET /api/admin/settings/bot": bot(true),
    "GET /api/admin/settings/llm": () => Response.json(state("None", null)),
    "PUT /api/admin/settings/llm": () =>
      Response.json(
        { detail: "The provider rejected the key: API key not valid" },
        { status: 400 }
      ),
  });
  renderAt(<Settings />);

  await screen.findByText("Not set");
  fireEvent.change(screen.getByLabelText("New API key"), {
    target: { value: "bad" },
  });
  fireEvent.click(screen.getByRole("button", { name: "Test and save" }));

  expect(await screen.findByText(/provider rejected the key/)).toBeTruthy();
  expect(screen.getByText("Not set")).toBeTruthy();
});

test("the demo Admin sees the assistant switch read-only and no key settings", async () => {
  stubApi({ "GET /api/admin/settings/bot": bot(false) });
  renderAt(<Settings />);

  const box = await screen.findByRole("checkbox", {
    name: "Answer Customers automatically",
  });
  expect((box as HTMLInputElement).disabled).toBe(true);
  expect(screen.queryByLabelText("New API key")).toBeNull();
});

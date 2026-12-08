import { cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import KnowledgeBase from "./pages/KnowledgeBase";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

test("picking a .md file fills Title and Body, and Add posts them as JSON", async () => {
  let posted: unknown = null;
  stubApi({
    "GET /api/admin/kb": () => Response.json([]),
  });
  const base = globalThis.fetch;
  vi.stubGlobal(
    "fetch",
    vi.fn(async (req: Request) => {
      if (req.method === "POST") {
        posted = await req.json();
        return Response.json({}, { status: 201 });
      }
      return base(req);
    })
  );
  renderAt(<KnowledgeBase />);

  fireEvent.change(await screen.findByLabelText(/Markdown or text file/), {
    target: {
      files: [
        new File(["# Hi\n\nBody text"], "refunds.md", {
          type: "text/markdown",
        }),
      ],
    },
  });
  await waitFor(() =>
    expect((screen.getByLabelText("Body") as HTMLTextAreaElement).value).toBe(
      "# Hi\n\nBody text"
    )
  );
  expect((screen.getByLabelText("Title") as HTMLInputElement).value).toBe(
    "refunds"
  );
  fireEvent.click(screen.getByRole("button", { name: "Add Article" }));

  await waitFor(() =>
    expect(posted).toEqual({
      title: "refunds",
      body: "# Hi\n\nBody text",
      audience: "Internal",
    })
  );
});

test("a 429 shows the server's message", async () => {
  stubApi({
    "GET /api/admin/kb": () => Response.json([]),
    "POST /api/admin/kb": () =>
      Response.json(
        {
          detail:
            "You've reached today's limit of 20 uploads. Try again tomorrow (UTC).",
        },
        { status: 429 }
      ),
  });
  renderAt(<KnowledgeBase />);
  fireEvent.change(await screen.findByLabelText("Title"), {
    target: { value: "T" },
  });
  fireEvent.change(screen.getByLabelText("Body"), { target: { value: "B" } });

  fireEvent.click(screen.getByRole("button", { name: "Add Article" }));

  expect((await screen.findByRole("alert")).textContent).toContain(
    "limit of 20 uploads"
  );
});

test("Delete is only offered when the server says canDelete", async () => {
  const row = (id: number, canDelete: boolean) => ({
    id,
    title: `A${id}`,
    status: "Ready",
    error: null,
    chunks: 2,
    isDemo: true,
    canDelete,
    createdAt: "2026-01-01T00:00:00Z",
  });
  stubApi({
    "GET /api/admin/kb": () => Response.json([row(1, true), row(2, false)]),
  });
  renderAt(<KnowledgeBase />);

  expect(await screen.findByText("A2")).toBeTruthy();
  expect(screen.getAllByRole("button", { name: "Delete" })).toHaveLength(1);
  // Anyone on this page can open an Article to read it.
  expect(screen.getByRole("link", { name: "A2" }).getAttribute("href")).toBe(
    "/kb/2"
  );
});

test("ticking Public posts the Article as Public", async () => {
  let posted: unknown;
  stubApi({ "GET /api/admin/kb": () => Response.json([]) });
  const base = globalThis.fetch;
  vi.stubGlobal(
    "fetch",
    vi.fn(async (req: Request) => {
      if (req.method === "POST") {
        posted = await req.json();
        return Response.json({}, { status: 201 });
      }
      return base(req);
    })
  );
  renderAt(<KnowledgeBase />);
  fireEvent.change(await screen.findByLabelText("Title"), {
    target: { value: "T" },
  });
  fireEvent.change(screen.getByLabelText("Body"), { target: { value: "B" } });
  fireEvent.click(screen.getByLabelText(/Public: may also ground/));
  fireEvent.click(screen.getByRole("button", { name: "Add Article" }));

  await waitFor(() =>
    expect(posted).toEqual({ title: "T", body: "B", audience: "Public" })
  );
});

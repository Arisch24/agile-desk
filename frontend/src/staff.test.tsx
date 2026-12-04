import { cleanup, fireEvent, screen } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import Staff from "./pages/Staff";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

test("Deactivate asks for confirmation, then the row shows Inactive", async () => {
  let active = true;
  const row = () => ({
    id: "a1",
    displayName: "Sam Agent",
    email: "sam@example.com",
    role: "Agent",
    active,
    isDemo: false,
  });
  stubApi({
    "GET /api/admin/staff": () => Response.json([row()]),
    "POST /api/admin/staff/a1/deactivate": () => {
      active = false;
      return Response.json(row());
    },
  });
  const confirm = vi.fn(() => true);
  vi.stubGlobal("confirm", confirm);
  renderAt(<Staff />);

  fireEvent.click(await screen.findByRole("button", { name: "Deactivate" }));

  expect(confirm).toHaveBeenCalledWith("Deactivate Sam Agent?");
  expect(await screen.findByText("Inactive")).toBeTruthy();
});

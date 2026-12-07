import { cleanup, fireEvent, screen } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import App from "./App";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const accounts = ["Customer", "Agent", "Admin"].map((role) => ({
  role,
  displayName: `Demo ${role}`,
  email: `${role.toLowerCase()}@x.example`,
  password: "Demo12345",
}));

test("an anonymous visit to / shows the three demo stubs, and Agent lands on the Queue", async () => {
  let signedIn = false;
  stubApi({
    "GET /api/auth/me": () =>
      signedIn
        ? Response.json({
            id: "1",
            email: "agent@x.example",
            displayName: "Demo Agent",
            role: "Agent",
          })
        : new Response(null, { status: 401 }),
    "GET /api/auth/demo-accounts": () => Response.json(accounts),
    "GET /api/agent/tickets": () => Response.json([]),
    "POST /api/auth/login": () => {
      signedIn = true;
      return new Response(null, { status: 204 });
    },
  });
  renderAt(<App />, "/");

  const agent = await screen.findByRole("button", { name: "Sign in as Agent" });
  await vi.waitFor(() => expect(agent.hasAttribute("disabled")).toBe(false));
  expect(
    screen.getByRole("button", { name: "Sign in as Customer" })
  ).toBeTruthy();
  expect(screen.getByRole("button", { name: "Sign in as Admin" })).toBeTruthy();
  fireEvent.click(agent);

  expect(await screen.findByRole("heading", { name: "Queue" })).toBeTruthy();
});

test("the sample sheets need no network beyond the session and demo accounts", async () => {
  stubApi({
    "GET /api/auth/me": () => new Response(null, { status: 401 }),
    "GET /api/auth/demo-accounts": () => Response.json(accounts),
  });
  renderAt(<App />, "/");

  expect(
    await screen.findByText("#0042 Charged twice this month")
  ).toBeTruthy();
  const paths = vi
    .mocked(fetch)
    .mock.calls.map(([r]) => new URL((r as Request).url).pathname);
  expect(
    paths.every((p) => p === "/api/auth/me" || p === "/api/auth/demo-accounts")
  ).toBe(true);
});

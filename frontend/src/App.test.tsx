import { cleanup, fireEvent, screen } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import App from "./App";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const anonymous = () => new Response(null, { status: 401 });

test("anonymous visitor to a protected route lands on the login page", async () => {
  stubApi({ "GET /api/auth/me": anonymous });
  renderAt(<App />, "/tickets");
  expect(await screen.findByRole("button", { name: "Log in" })).toBeTruthy();
});

test("a Customer sent to the Agent queue is redirected to their own home", async () => {
  stubApi({
    "GET /api/auth/me": () =>
      Response.json({
        id: "1",
        email: "c@x.example",
        displayName: "Cat",
        role: "Customer",
      }),
  });
  renderAt(<App />, "/queue");
  expect(
    await screen.findByRole("heading", { name: /My Tickets/ })
  ).toBeTruthy();
});

test("a 401 on login shows the error", async () => {
  stubApi({
    "GET /api/auth/me": anonymous,
    "POST /api/auth/login": () =>
      Response.json(
        {
          title: "Unauthorized",
          detail: "Invalid email or password.",
          status: 401,
        },
        { status: 401 }
      ),
  });
  renderAt(<App />, "/login");
  fireEvent.change(await screen.findByLabelText("Email"), {
    target: { value: "a@x.example" },
  });
  fireEvent.change(screen.getByLabelText("Password"), {
    target: { value: "nope" },
  });
  fireEvent.click(screen.getByRole("button", { name: "Log in" }));
  expect(await screen.findByText("Invalid email or password.")).toBeTruthy();
});

test("a demo account button signs in with that account's credentials", async () => {
  const login = vi.fn(() => new Response(null, { status: 204 }));
  stubApi({
    "GET /api/auth/me": anonymous,
    "GET /api/auth/demo-accounts": () =>
      Response.json([
        {
          role: "Admin",
          displayName: "Demo Admin",
          email: "demo-admin@x.example",
          password: "DemoAdmin123",
        },
      ]),
    "POST /api/auth/login": login,
  });
  renderAt(<App />, "/login");
  fireEvent.click(
    await screen.findByRole("button", { name: "Sign in as Admin" })
  );
  await vi.waitFor(() => expect(login).toHaveBeenCalled());
  const req = vi
    .mocked(fetch)
    .mock.calls.map(([r]) => r as Request)
    .find((r) => r.url.endsWith("/api/auth/login"))!;
  expect(await req.clone().json()).toEqual({
    email: "demo-admin@x.example",
    password: "DemoAdmin123",
  });
});

test("a rate-limited login (429, empty body) shows an error instead of looking like success", async () => {
  stubApi({
    "GET /api/auth/me": anonymous,
    "POST /api/auth/login": () =>
      new Response(null, { status: 429, headers: { "Content-Length": "0" } }),
  });
  renderAt(<App />, "/login");
  fireEvent.change(await screen.findByLabelText("Email"), {
    target: { value: "a@x.example" },
  });
  fireEvent.change(screen.getByLabelText("Password"), {
    target: { value: "whatever1" },
  });
  fireEvent.click(screen.getByRole("button", { name: "Log in" }));
  expect(await screen.findByRole("alert")).toBeTruthy();
});

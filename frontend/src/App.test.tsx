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
  expect(await screen.findByText(/My Tickets/)).toBeTruthy();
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

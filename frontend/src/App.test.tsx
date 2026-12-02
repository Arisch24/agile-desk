import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import App from "./App";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function renderApp() {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <App />
    </QueryClientProvider>
  );
}

test("shows healthy state from the API", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => Response.json({ status: "Healthy", database: true }))
  );
  renderApp();
  expect(await screen.findByText(/API healthy · DB ok/)).toBeTruthy();
});

test("shows DB down when the database check fails", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => Response.json({ status: "Unhealthy", database: false }))
  );
  renderApp();
  expect(await screen.findByText(/API unhealthy · DB down/)).toBeTruthy();
});

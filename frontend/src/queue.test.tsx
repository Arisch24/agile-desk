import { cleanup, fireEvent, screen } from "@testing-library/react";
import { useLocation } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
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
  expect(screen.getByTestId("search").textContent).toBe("?status=Pending");
  const urls = vi.mocked(fetch).mock.calls.map(([req]) => (req as Request).url);
  expect(
    urls.some((u) => u.includes("/api/agent/tickets?status=Pending"))
  ).toBe(true);
});

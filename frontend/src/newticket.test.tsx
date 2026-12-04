import { cleanup, fireEvent, screen } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import NewTicket from "./pages/NewTicket";
import { renderAt, stubApi } from "./test-utils";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

test("a 429 shows the server's message and keeps what was typed", async () => {
  stubApi({
    "POST /api/tickets": () =>
      Response.json(
        {
          detail:
            "You've reached today's limit of 10 Tickets. Try again tomorrow (UTC).",
        },
        { status: 429 }
      ),
  });
  renderAt(<NewTicket />);
  fireEvent.change(screen.getByLabelText("Subject"), {
    target: { value: "Broken" },
  });
  fireEvent.change(screen.getByLabelText("Message"), {
    target: { value: "It broke" },
  });

  fireEvent.click(screen.getByRole("button", { name: "Raise Ticket" }));

  expect((await screen.findByRole("alert")).textContent).toContain(
    "today's limit of 10"
  );
  expect((screen.getByLabelText("Subject") as HTMLInputElement).value).toBe(
    "Broken"
  );
  expect((screen.getByLabelText("Message") as HTMLTextAreaElement).value).toBe(
    "It broke"
  );
});

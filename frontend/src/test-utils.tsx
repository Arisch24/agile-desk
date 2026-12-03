import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render } from "@testing-library/react";
import type { ReactElement } from "react";
import { MemoryRouter } from "react-router";
import { vi } from "vitest";

// Stubs fetch with a handler keyed by "METHOD /path"; unknown routes 404.
export function stubApi(routes: Record<string, () => Response>) {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (req: Request) => {
      const handler = routes[`${req.method} ${new URL(req.url).pathname}`];
      return handler ? handler() : new Response(null, { status: 404 });
    })
  );
}

export function renderAt(ui: ReactElement, path = "/") {
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter initialEntries={[path]}>{ui}</MemoryRouter>
    </QueryClientProvider>
  );
}

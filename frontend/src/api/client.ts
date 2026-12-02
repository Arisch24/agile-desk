import createClient from "openapi-fetch";
import type { paths } from "./schema";

// Same-origin in dev (Vite proxy) and prod (served by the API). An absolute base
// keeps `new Request()` valid under jsdom; fetch is late-bound so tests can stub it.
export const api = createClient<paths>({
  baseUrl: location.origin,
  fetch: (request) => globalThis.fetch(request),
});

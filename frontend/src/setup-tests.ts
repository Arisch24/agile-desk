import { vi } from "vitest";

// jsdom has no real server to hold a live connection to.
vi.mock("@/live", () => ({ useLiveUpdates: () => undefined }));

import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import path from "node:path";
import { defineConfig } from "vitest/config";

const api = "http://localhost:5080";

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { "@": path.resolve(import.meta.dirname, "./src") } },
  server: {
    proxy: {
      "/api": api,
      "/hubs": { target: api, ws: true },
    },
  },
  // The .NET app serves the built SPA from its wwwroot (same-origin, no CORS).
  build: { outDir: "../backend/AgileDesk.Api/wwwroot", emptyOutDir: true },
  test: { environment: "jsdom", setupFiles: ["./src/setup-tests.ts"] },
});

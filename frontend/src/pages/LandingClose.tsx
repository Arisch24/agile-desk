import { links } from "@/landing";

const parts = [
  ".NET 10 Minimal API",
  "EF Core on PostgreSQL with pgvector",
  "SignalR",
  "Microsoft.Extensions.AI (Gemini)",
  "React 19, TypeScript, Vite",
  "TanStack Query",
  "Tailwind and shadcn/ui",
  "Testcontainers and Vitest",
  "Docker on Render, Neon Postgres",
];

export function LandingClose() {
  return (
    <>
      <section className="border-t border-ink py-12">
        <h2 className="text-2xl font-semibold">Parts used</h2>
        <ul className="mt-4 grid sm:grid-cols-2 sm:gap-x-8">
          {parts.map((p) => (
            <li key={p} className="border-b py-2">
              {p}
            </li>
          ))}
        </ul>
      </section>
      <section className="flex flex-col items-start gap-3 border-t border-ink py-12">
        <h2 className="text-2xl font-semibold">Read the work</h2>
        <p className="max-w-[60ch] text-muted-foreground">
          Source, tests, CI and the architecture decision records.
        </p>
        {links.repo ? (
          <p className="flex gap-4">
            <a href={links.repo} className="text-primary underline">
              Repository
            </a>
            <a
              href={`${links.repo}/tree/main/docs/adr`}
              className="text-primary underline"
            >
              Read the ADRs
            </a>
          </p>
        ) : (
          <p className="text-muted-foreground">[repository link to be added]</p>
        )}
        <a href="#try" className="text-primary underline">
          Back to the demo stubs
        </a>
      </section>
      <footer className="border-t border-ink py-4 text-sm">
        Public demo: everyone shares the demo accounts. Don't enter personal
        information.
      </footer>
    </>
  );
}

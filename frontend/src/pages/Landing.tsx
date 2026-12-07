import { useEffect, useState } from "react";
import { Link } from "react-router";
import { homeFor, type Role } from "@/auth";
import { links } from "@/landing";
import { LandingClose } from "@/pages/LandingClose";
import { LandingSheets } from "@/pages/LandingSheets";
import { useDemoAccounts, useSignIn } from "@/useSignIn";

const stubs: { role: Role; paper: string; sees: string }[] = [
  {
    role: "Customer",
    paper: "bg-card",
    sees: "Raise a Ticket and follow the replies.",
  },
  {
    role: "Agent",
    paper: "bg-carbon",
    sees: "Work the Queue: Triage, drafts, notes.",
  },
  {
    role: "Admin",
    paper: "bg-copy-pink",
    sees: "Manage staff and the Knowledge Base.",
  },
];

// The demo logins as tear-off stubs.
function Stubs() {
  const demo = useDemoAccounts();
  const { signIn, errors, pending } = useSignIn();
  // The free host sleeps when idle: say so instead of looking broken.
  const [slow, setSlow] = useState(false);
  useEffect(() => {
    const t = setTimeout(() => setSlow(true), 2000);
    return () => clearTimeout(t);
  }, []);

  if (demo.isError || demo.data?.length === 0)
    return (
      <p className="p-4 text-sm">
        The demo accounts are unavailable.{" "}
        <Link to="/login" className="underline">
          Log in
        </Link>
      </p>
    );

  return (
    <div className="flex flex-col">
      {demo.isPending && (
        <p role="status" className="px-4 pt-3 text-sm">
          {slow ? "Waking the server…" : "Loading the demo…"}
        </p>
      )}
      {stubs.map(({ role, paper, sees }) => {
        const account = demo.data?.find((a) => a.role === role);
        const busy = !!account && pending === account.email;
        return (
          <button
            key={role}
            type="button"
            aria-label={`Sign in as ${role}`}
            data-primary-stub={role === "Agent" || undefined}
            disabled={!account || pending !== null}
            onClick={() =>
              signIn(account!.email, account!.password, homeFor(role))
            }
            className={`flex flex-1 cursor-pointer flex-col items-start gap-1 border-b border-dashed border-ink p-4 text-left transition-[translate] duration-150 last:border-b-0 hover:enabled:translate-x-1 focus-visible:outline-2 focus-visible:outline-offset-[-4px] focus-visible:outline-ink disabled:cursor-default ${paper}`}
          >
            <span className="text-lg font-semibold">
              {busy ? "Signing in…" : `Try as ${role}`}
            </span>
            <span className="text-sm">{sees}</span>
          </button>
        );
      })}
      {errors.map((e) => (
        <p key={e} role="alert" className="p-4 text-sm text-destructive">
          {e}
        </p>
      ))}
    </div>
  );
}

function Filed({ label, href }: { label: string; href: string | null }) {
  return (
    <div className="border border-ink/40 px-3 py-2">
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="text-sm">
        {href ? (
          <a href={href} className="text-primary underline">
            {label} profile
          </a>
        ) : (
          <span className="text-muted-foreground">[link to be added]</span>
        )}
      </dd>
    </div>
  );
}

export default function Landing() {
  return (
    <main className="mx-auto max-w-6xl p-3 sm:p-6">
      <section
        id="try"
        className="grid border border-ink bg-card lg:min-h-[calc(100svh-3rem)] lg:grid-cols-[1fr_22rem]"
      >
        <div className="flex flex-col justify-between gap-8 p-6 sm:p-10">
          <div data-thesis className="flex flex-col gap-4">
            <h1 className="text-5xl font-semibold tracking-tight sm:text-7xl">
              Agile Desk
            </h1>
            <p className="max-w-[32ch] text-xl text-balance sm:text-2xl">
              A help desk where AI sorts every Ticket and drafts grounded
              replies, and people stay in charge.
            </p>
            <p className="max-w-[60ch] text-muted-foreground">
              A portfolio project: .NET 10, React and TypeScript, PostgreSQL
              with pgvector. Pick a stub and try the real thing.
            </p>
          </div>
          <div className="flex flex-col gap-2">
            <h2 className="text-sm font-medium">Filed by</h2>
            <dl className="grid gap-2 sm:grid-cols-2">
              <Filed label="GitHub" href={links.github} />
              <Filed label="LinkedIn" href={links.linkedin} />
            </dl>
          </div>
        </div>
        <div className="grid border-t-2 border-dashed border-ink lg:border-t-0 lg:border-l-2">
          <Stubs />
        </div>
      </section>
      <LandingSheets />
      <LandingClose />
    </main>
  );
}

import { useState, type FormEvent } from "react";
import { Link, Navigate } from "react-router";
import { AuthCard, Field, FormErrors } from "@/components/AuthCard";
import { Button } from "@/components/ui/button";
import { Separator } from "@/components/ui/separator";
import { homeFor, useMe } from "@/auth";
import { useDemoAccounts, useSignIn } from "@/useSignIn";

// The three copies of the pad: white for the Customer, carbon for staff, pink for the Admin.
const stub: Record<string, string> = {
  Customer: "bg-card",
  Agent: "bg-carbon",
  Admin: "bg-copy-pink",
};

export default function Login() {
  const me = useMe();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const { signIn, errors, pending: signingIn } = useSignIn();
  const pending = signingIn !== null;
  const demo = useDemoAccounts();

  if (me.data) return <Navigate to={homeFor(me.data.role)} replace />;

  function submit(e: FormEvent) {
    e.preventDefault();
    return signIn(email, password);
  }

  return (
    <AuthCard title="Log in">
      <form onSubmit={submit} className="flex flex-col gap-4">
        <Field
          id="email"
          label="Email"
          type="email"
          autoComplete="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
        />
        <Field
          id="password"
          label="Password"
          type="password"
          autoComplete="current-password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          required
        />
        <FormErrors errors={errors} />
        <Button type="submit" disabled={pending}>
          {pending ? "Logging in…" : "Log in"}
        </Button>
      </form>
      <p className="text-sm text-muted-foreground">
        No account?{" "}
        <Link
          to="/signup"
          className="text-foreground underline underline-offset-4"
        >
          Sign up
        </Link>
      </p>

      {demo.data && demo.data.length > 0 && (
        <>
          <Separator />
          <section
            className="flex flex-col gap-3"
            aria-labelledby="demo-heading"
          >
            <div>
              <h2 id="demo-heading" className="text-sm font-medium">
                Try a demo account
              </h2>
              <p className="mt-1 text-xs text-muted-foreground">
                Shared and public: everyone sees what others do here. Don't
                enter real information.
              </p>
            </div>
            <ul className="flex flex-col gap-2">
              {demo.data.map((a) => (
                <li
                  key={a.role}
                  className={`flex flex-wrap items-center justify-between gap-x-3 gap-y-2 border border-ink/30 p-3 ${stub[a.role] ?? "bg-card"}`}
                >
                  <div className="min-w-0 flex-1 basis-44 text-sm">
                    <p className="font-medium">{a.role}</p>
                    <p className="font-mono text-xs break-all">{a.email}</p>
                    <p className="font-mono text-xs">{a.password}</p>
                  </div>
                  <Button
                    variant="outline"
                    size="sm"
                    disabled={pending}
                    aria-label={`Sign in as ${a.role}`}
                    onClick={() => signIn(a.email, a.password)}
                  >
                    Sign in
                  </Button>
                </li>
              ))}
            </ul>
          </section>
        </>
      )}
    </AuthCard>
  );
}

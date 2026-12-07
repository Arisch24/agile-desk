import { useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate } from "react-router";
import { api } from "@/api/client";
import { AuthCard, Field, FormErrors } from "@/components/AuthCard";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { errorMessages, homeFor, useMe } from "@/auth";

export default function Signup() {
  const me = useMe();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [displayName, setDisplayName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [pending, setPending] = useState(false);

  if (me.data) return <Navigate to={homeFor(me.data.role)} replace />;

  async function submit(e: FormEvent) {
    e.preventDefault();
    setPending(true);
    setErrors([]);
    const { error, response } = await api.POST("/api/auth/register", {
      body: { email, password, displayName },
    });
    if (!response.ok) {
      setErrors(errorMessages(error));
      setPending(false);
      return;
    }
    await queryClient.invalidateQueries({ queryKey: ["me"] });
    navigate("/");
  }

  return (
    <AuthCard title="Create a Customer account">
      <Alert className="border-2 border-ink font-medium">
        <AlertDescription>
          This is a public demo. Staff, including the shared demo logins, can
          read your Tickets. Everything is wiped daily. Don't enter personal
          information.
        </AlertDescription>
      </Alert>
      <form onSubmit={submit} className="flex flex-col gap-4">
        <Field
          id="name"
          label="Name"
          autoComplete="name"
          value={displayName}
          onChange={(e) => setDisplayName(e.target.value)}
          maxLength={100}
          required
        />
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
          autoComplete="new-password"
          hint="At least 8 characters, with a digit, a lowercase and an uppercase letter."
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          required
        />
        <FormErrors errors={errors} />
        <Button type="submit" disabled={pending}>
          {pending ? "Creating account…" : "Sign up"}
        </Button>
      </form>
      <p className="text-sm text-muted-foreground">
        Have an account?{" "}
        <Link
          to="/login"
          className="text-foreground underline underline-offset-4"
        >
          Log in
        </Link>
      </p>
    </AuthCard>
  );
}

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate } from "react-router";
import { api } from "@/api/client";
import { errorMessages, homeFor, useMe } from "@/auth";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

export default function Login() {
  const me = useMe();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const demo = useQuery({
    queryKey: ["demo-accounts"],
    queryFn: async () =>
      (await api.GET("/api/auth/demo-accounts")).data ?? null,
  });

  if (me.data) return <Navigate to={homeFor(me.data.role)} replace />;

  async function signIn(email: string, password: string) {
    const { error } = await api.POST("/api/auth/login", {
      body: { email, password },
    });
    if (error) return setErrors(errorMessages(error));
    await queryClient.invalidateQueries({ queryKey: ["me"] });
    navigate("/");
  }

  function submit(e: FormEvent) {
    e.preventDefault();
    return signIn(email, password);
  }

  return (
    <div className="mx-auto flex max-w-sm flex-col gap-4 p-6">
      <Card>
        <CardHeader>
          <CardTitle>Log in</CardTitle>
        </CardHeader>
        <CardContent>
          <form onSubmit={submit} className="flex flex-col gap-3">
            <Label htmlFor="email">Email</Label>
            <Input
              id="email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
            <Label htmlFor="password">Password</Label>
            <Input
              id="password"
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
            {errors.map((m) => (
              <p key={m} role="alert" className="text-sm text-red-600">
                {m}
              </p>
            ))}
            <Button type="submit">Log in</Button>
          </form>
          <p className="mt-3 text-sm">
            No account?{" "}
            <Link to="/signup" className="underline">
              Sign up
            </Link>
          </p>
        </CardContent>
      </Card>
      {demo.data && demo.data.length > 0 && (
        <Card>
          <CardHeader>
            <CardTitle>Try a demo account</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-3 text-sm">
            <p className="text-neutral-500">
              Shared and public: everyone sees what others do here. Don't enter
              real information.
            </p>
            {demo.data.map((a) => (
              <div
                key={a.role}
                className="flex items-center justify-between gap-3"
              >
                <div>
                  <p className="font-medium">{a.role}</p>
                  <p className="text-neutral-500">
                    {a.email} / {a.password}
                  </p>
                </div>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => signIn(a.email, a.password)}
                >
                  Sign in as {a.role}
                </Button>
              </div>
            ))}
          </CardContent>
        </Card>
      )}
    </div>
  );
}

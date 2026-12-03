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
    queryKey: ["demo-login"],
    queryFn: async () => (await api.GET("/api/auth/demo-login")).data ?? null,
  });

  if (me.data) return <Navigate to={homeFor(me.data.role)} replace />;

  async function submit(e: FormEvent) {
    e.preventDefault();
    const { error } = await api.POST("/api/auth/login", {
      body: { email, password },
    });
    if (error) return setErrors(errorMessages(error));
    await queryClient.invalidateQueries({ queryKey: ["me"] });
    navigate("/");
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
      {demo.data && (
        <Card>
          <CardHeader>
            <CardTitle>Try as demo Agent</CardTitle>
          </CardHeader>
          <CardContent className="flex flex-col gap-2 text-sm">
            <p>
              {demo.data.email} / {demo.data.password}
            </p>
            <Button
              variant="outline"
              onClick={() => {
                setEmail(demo.data.email);
                setPassword(demo.data.password);
              }}
            >
              Fill in
            </Button>
          </CardContent>
        </Card>
      )}
    </div>
  );
}

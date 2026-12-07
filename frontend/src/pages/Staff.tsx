import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { api } from "@/api/client";
import { AdminHeading } from "@/components/AdminHeading";
import { errorMessages } from "@/auth";
import { Field, FormErrors } from "@/components/AuthCard";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";

export default function Staff() {
  const queryClient = useQueryClient();
  const [email, setEmail] = useState("");
  const [displayName, setDisplayName] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const staff = useQuery({
    queryKey: ["admin-staff"],
    queryFn: async () => {
      const { data } = await api.GET("/api/admin/staff");
      if (!data) throw new Error("Could not load staff");
      return data;
    },
  });
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: ["admin-staff"] });

  async function create(e: FormEvent) {
    e.preventDefault();
    setErrors([]);
    const { error, response } = await api.POST("/api/admin/staff", {
      body: { email, displayName, password },
    });
    if (!response.ok) return setErrors(errorMessages(error));
    setEmail("");
    setDisplayName("");
    setPassword("");
    await refresh();
  }

  async function act(action: "promote" | "deactivate", id: string) {
    setErrors([]);
    const path =
      action === "promote"
        ? "/api/admin/staff/{id}/promote"
        : "/api/admin/staff/{id}/deactivate";
    const { error, response } = await api.POST(path, {
      params: { path: { id } },
    });
    if (!response.ok) return setErrors(errorMessages(error));
    await refresh();
  }

  return (
    <div className="flex flex-col gap-6">
      <AdminHeading>Staff</AdminHeading>
      <FormErrors errors={errors} />
      {staff.isPending && <Skeleton className="h-16 w-full" />}
      {staff.isError && <p role="alert">Could not load staff.</p>}
      <div className="flex flex-col gap-2">
        {staff.data?.map((s) => (
          <Card key={s.id} className={s.active ? "" : "bg-muted"}>
            <CardContent className="flex flex-wrap items-center justify-between gap-3">
              <div className="min-w-0">
                <p
                  className={`font-medium ${s.active ? "" : "text-muted-foreground line-through"}`}
                >
                  {s.displayName}
                </p>
                <p className="truncate text-sm text-muted-foreground">
                  {s.email}
                </p>
              </div>
              <div className="flex items-center gap-2">
                <Badge variant="secondary">{s.role}</Badge>
                {!s.active && <Badge variant="outline">Inactive</Badge>}
                {s.active && s.role === "Agent" && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => act("promote", s.id)}
                  >
                    Promote
                  </Button>
                )}
                {s.active && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => {
                      if (window.confirm(`Deactivate ${s.displayName}?`))
                        void act("deactivate", s.id);
                    }}
                  >
                    Deactivate
                  </Button>
                )}
              </div>
            </CardContent>
          </Card>
        ))}
      </div>
      <form onSubmit={create} className="flex flex-col gap-4">
        <h2 className="font-medium">Create an Agent</h2>
        <Field
          id="name"
          label="Name"
          value={displayName}
          onChange={(e) => setDisplayName(e.target.value)}
          maxLength={100}
          required
        />
        <Field
          id="email"
          label="Email"
          type="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
        />
        <Field
          id="password"
          label="Initial password"
          type="password"
          autoComplete="new-password"
          hint="At least 8 characters, with a digit, a lowercase and an uppercase letter."
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          required
        />
        <Button type="submit" className="self-start">
          Create Agent
        </Button>
      </form>
    </div>
  );
}

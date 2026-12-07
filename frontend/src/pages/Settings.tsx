import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { api } from "@/api/client";
import { AdminHeading } from "@/components/AdminHeading";
import { errorMessages } from "@/auth";
import { Field, FormErrors } from "@/components/AuthCard";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";

const KEY = ["llm-settings"];

const BOT = ["bot-settings"];

export default function Settings() {
  const queryClient = useQueryClient();
  const [error, setError] = useState("");
  const bot = useQuery({
    queryKey: BOT,
    queryFn: async () => {
      const { data } = await api.GET("/api/admin/settings/bot");
      if (!data) throw new Error("Could not load settings");
      return data;
    },
  });

  async function toggle(enabled: boolean) {
    setError("");
    const { data, response } = await api.PUT("/api/admin/settings/bot", {
      body: { enabled },
    });
    if (!response.ok || !data) return setError("Could not change the setting.");
    queryClient.setQueryData(BOT, data);
  }

  return (
    <div className="flex flex-col gap-8">
      <AdminHeading>Settings</AdminHeading>
      {bot.isPending && <p>Loading…</p>}
      {bot.isError && <p role="alert">Could not load settings.</p>}
      {bot.data && (
        <section className="flex flex-col gap-2" aria-label="AI assistant">
          <h2 className="font-medium">AI assistant</h2>
          <label className="flex items-center gap-2">
            <input
              type="checkbox"
              checked={bot.data.enabled}
              disabled={!bot.data.canChange}
              onChange={(e) => void toggle(e.target.checked)}
            />
            Answer Customers automatically
          </label>
          <p className="text-sm text-muted-foreground">
            It answers only from Public Articles when confident, and hands over
            to an Agent otherwise.
            {!bot.data.canChange && " Read only on the demo account."}
          </p>
          {error && <p role="alert">{error}</p>}
        </section>
      )}
      {bot.data?.canChange && <ApiKeySettings />}
      {bot.data?.canChange && <DemoData />}
    </div>
  );
}

function DemoData() {
  const queryClient = useQueryClient();
  const [notice, setNotice] = useState("");

  async function reset() {
    if (!window.confirm("Delete all Tickets and visitor accounts?")) return;
    setNotice("Resetting…");
    const { response } = await api.POST("/api/admin/demo/reset");
    setNotice(response.ok ? "Demo data reset." : "Could not reset.");
    await queryClient.invalidateQueries();
  }

  return (
    <section className="flex flex-col items-start gap-2" aria-label="Demo data">
      <h2 className="font-medium">Demo data</h2>
      <p className="text-sm text-muted-foreground">
        Resets by itself once a day: Tickets and visitor accounts are removed
        and samples are added.
      </p>
      <Button variant="outline" onClick={() => void reset()}>
        Reset now
      </Button>
      {notice && <p role="status">{notice}</p>}
    </section>
  );
}

function ApiKeySettings() {
  const queryClient = useQueryClient();
  const [apiKey, setApiKey] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [notice, setNotice] = useState("");

  const settings = useQuery({
    queryKey: KEY,
    queryFn: async () => {
      const { data } = await api.GET("/api/admin/settings/llm");
      if (!data) throw new Error("Could not load settings");
      return data;
    },
  });

  const save = useMutation({
    mutationFn: async () => {
      const { data, error, response } = await api.PUT(
        "/api/admin/settings/llm",
        { body: { apiKey } }
      );
      if (!response.ok) throw new Error(errorMessages(error).join(" "));
      return data!;
    },
    onSuccess: (data) => {
      queryClient.setQueryData(KEY, data);
      setApiKey("");
      setNotice("Key tested and saved.");
    },
    onError: (e) => setErrors([e.message]),
  });

  const test = useMutation({
    mutationFn: async () => {
      const { data } = await api.POST("/api/admin/settings/llm/test");
      if (!data) throw new Error("Could not run the test");
      return data;
    },
    onSuccess: (r) =>
      r.ok
        ? setNotice("The key works.")
        : setErrors([r.error ?? "The key failed."]),
    onError: (e) => setErrors([e.message]),
  });

  const useEnv = useMutation({
    mutationFn: async () => {
      const { data, response } = await api.DELETE("/api/admin/settings/llm");
      if (!response.ok || !data)
        throw new Error("Could not remove the saved key.");
      return data;
    },
    onSuccess: (data) => {
      queryClient.setQueryData(KEY, data);
      setNotice("Using the environment key.");
    },
    onError: (e) => setErrors([e.message]),
  });

  const reset = () => {
    setErrors([]);
    setNotice("");
  };

  function submit(e: FormEvent) {
    e.preventDefault();
    reset();
    save.mutate();
  }

  const s = settings.data;
  const sourceText =
    s?.source === "Database"
      ? "Saved in Settings"
      : s?.source === "Environment"
        ? "From the server environment"
        : "Not set";
  const busy = save.isPending || test.isPending || useEnv.isPending;

  return (
    <div className="flex flex-col gap-6">
      {settings.isPending && <p>Loading…</p>}
      {settings.isError && <p role="alert">Could not load settings.</p>}
      {s && (
        <section className="flex flex-col gap-3" aria-label="Gemini API key">
          <h2 className="font-medium">Gemini API key</h2>
          <div className="flex flex-wrap items-center gap-2 text-sm">
            <Badge variant={s.source === "None" ? "outline" : "secondary"}>
              {sourceText}
            </Badge>
            {s.last4 && <span>Ends in …{s.last4}</span>}
            <span className="text-muted-foreground">Model {s.model}</span>
          </div>
          {s.updatedBy && (
            <p className="text-sm text-muted-foreground">
              Last changed by {s.updatedBy}.
            </p>
          )}
          <p className="text-sm text-muted-foreground">
            The key is checked with one test call before it is saved, and is
            never shown again.
          </p>
        </section>
      )}
      <FormErrors errors={errors} />
      {notice && (
        <p role="status" className="text-sm">
          {notice}
        </p>
      )}
      <form onSubmit={submit} className="flex flex-col gap-4">
        <Field
          id="apiKey"
          label="New API key"
          type="password"
          autoComplete="off"
          maxLength={200}
          value={apiKey}
          onChange={(e) => setApiKey(e.target.value)}
          required
        />
        <div className="flex flex-wrap gap-2">
          <Button type="submit" disabled={busy || !apiKey.trim()}>
            {save.isPending ? "Testing…" : "Test and save"}
          </Button>
          <Button
            type="button"
            variant="outline"
            disabled={busy || s?.source === "None"}
            onClick={() => {
              reset();
              test.mutate();
            }}
          >
            Test current key
          </Button>
          {s?.source === "Database" && (
            <Button
              type="button"
              variant="outline"
              disabled={busy}
              onClick={() => {
                reset();
                useEnv.mutate();
              }}
            >
              Use environment key
            </Button>
          )}
        </div>
      </form>
    </div>
  );
}

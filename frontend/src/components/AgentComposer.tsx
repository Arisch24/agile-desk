import { useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { api } from "@/api/client";
import { errorMessages } from "@/auth";
import { FormErrors } from "@/components/AuthCard";
import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/textarea";

type Kind = "Reply" | "InternalNote";

export function AgentComposer({ ticketId }: { ticketId: number }) {
  const queryClient = useQueryClient();
  const [kind, setKind] = useState<Kind>("Reply");
  const [body, setBody] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [pending, setPending] = useState(false);
  const [suggesting, setSuggesting] = useState(false);
  const [sources, setSources] = useState<
    { id: number; title: string }[] | null
  >(null);
  const path = { id: ticketId };

  async function run(
    action: () => Promise<{ error?: unknown; response: Response }>,
    clear: boolean
  ) {
    setPending(true);
    setErrors([]);
    const { error, response } = await action();
    setPending(false);
    if (!response.ok) return setErrors(errorMessages(error));
    if (clear) setBody("");
    await queryClient.invalidateQueries({ queryKey: ["queue"] });
  }

  // Fills the box with an AI draft. Never sends: the Agent reviews, edits and presses Send.
  async function suggest() {
    setSuggesting(true);
    setErrors([]);
    const { data, error, response } = await api.POST(
      "/api/agent/tickets/{id}/suggest-reply",
      { params: { path } }
    );
    setSuggesting(false);
    if (!response.ok || !data) return setErrors(errorMessages(error));
    setSources(
      data.sources.map((s) => ({ id: Number(s.articleId), title: s.title }))
    );
    if (!data.draft) return;
    if (body.trim() && !window.confirm("Replace your draft?")) return;
    setBody(data.draft);
  }

  const send = (resolve: boolean) =>
    run(
      () =>
        api.POST("/api/agent/tickets/{id}/messages", {
          params: { path },
          body: { body, kind, resolve },
        }),
      true
    );

  function submit(e: FormEvent) {
    e.preventDefault();
    return send(false);
  }

  const note = kind === "InternalNote";
  return (
    <form onSubmit={submit} className="flex flex-col gap-3">
      <div className="flex gap-2" role="group" aria-label="Message type">
        {(["Reply", "InternalNote"] as const).map((k) => (
          <Button
            key={k}
            type="button"
            size="sm"
            variant={kind === k ? "default" : "outline"}
            aria-pressed={kind === k}
            onClick={() => setKind(k)}
          >
            {k === "Reply" ? "Reply" : "Internal Note"}
          </Button>
        ))}
      </div>
      <Textarea
        aria-label={note ? "Internal Note" : "Reply"}
        placeholder={
          note ? "Only Agents can see this." : "The Customer will see this."
        }
        value={body}
        onChange={(e) => setBody(e.target.value)}
        maxLength={5000}
        rows={5}
        required
        className={note ? "bg-amber-50 dark:bg-amber-950/30" : ""}
      />
      {!note && (
        <div className="flex flex-col gap-1">
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="self-start"
            disabled={suggesting || pending}
            onClick={suggest}
          >
            {suggesting ? "Drafting…" : "Suggest reply"}
          </Button>
          {sources &&
            (sources.length > 0 ? (
              <p className="text-sm text-muted-foreground">
                Based on:{" "}
                {sources.map((a, i) => (
                  <span key={a.id}>
                    {i > 0 && ", "}
                    <Link
                      to={`/kb/${a.id}`}
                      className="text-foreground underline underline-offset-4"
                    >
                      {a.title}
                    </Link>
                  </span>
                ))}
              </p>
            ) : (
              <p className="text-sm text-muted-foreground">
                No matching Articles found.
              </p>
            ))}
        </div>
      )}
      <FormErrors errors={errors} />
      <div className="flex flex-wrap gap-2">
        <Button type="submit" disabled={pending}>
          {note ? "Add note" : "Send"}
        </Button>
        <Button
          type="button"
          variant="outline"
          disabled={pending || note || !body.trim()}
          onClick={() => send(true)}
        >
          Send & resolve
        </Button>
        <Button
          type="button"
          variant="ghost"
          disabled={pending}
          onClick={() =>
            run(
              () =>
                api.POST("/api/agent/tickets/{id}/resolve", {
                  params: { path },
                }),
              false
            )
          }
        >
          Resolve
        </Button>
      </div>
    </form>
  );
}

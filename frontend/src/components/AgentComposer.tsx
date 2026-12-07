import { useQueryClient } from "@tanstack/react-query";
import { useState, type FormEvent } from "react";
import { Link } from "react-router";
import { api } from "@/api/client";
import type { components } from "@/api/schema";
import { errorMessages } from "@/auth";
import { FormErrors } from "@/components/AuthCard";
import { Quota } from "@/components/Quota";
import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/textarea";

type Kind = "Reply" | "InternalNote";
type Draft = components["schemas"]["DraftDto"];

function SourceLinks({ sources }: { sources: Draft["sources"] }) {
  return (
    <p className="text-sm text-muted-foreground">
      Based on:{" "}
      {sources.map((a, i) => (
        <span key={a.articleId}>
          {i > 0 && ", "}
          <Link
            to={`/kb/${a.articleId}`}
            className="text-foreground underline underline-offset-4"
          >
            {a.title}
          </Link>
        </span>
      ))}
    </p>
  );
}

export function AgentComposer({
  ticketId,
  draft,
  latestCustomerMessageId,
}: {
  ticketId: number;
  draft?: Draft | null;
  latestCustomerMessageId?: number;
}) {
  const queryClient = useQueryClient();
  const [kind, setKind] = useState<Kind>("Reply");
  const [body, setBody] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [pending, setPending] = useState(false);
  const [suggesting, setSuggesting] = useState(false);
  const [sources, setSources] = useState<Draft["sources"] | null>(null);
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
    void queryClient.invalidateQueries({ queryKey: ["tickets", "quota"] });
    if (!response.ok || !data) return setErrors(errorMessages(error));
    setSources(data.sources);
    await queryClient.invalidateQueries({ queryKey: ["queue"] });
    if (data.draft) fill(data.draft);
  }

  function fill(text: string) {
    if (body.trim() && !window.confirm("Replace your draft?")) return;
    setBody(text);
  }

  const stale = draft && Number(draft.forMessageId) !== latestCustomerMessageId;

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
    <form
      onSubmit={submit}
      className={`flex flex-col gap-3 ${note ? "bg-carbon p-3" : ""}`}
    >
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
      />
      {!note && (
        <div className="flex flex-col items-start gap-2">
          {draft && (
            <section
              aria-label="AI draft"
              className="flex w-full flex-col items-start gap-2 bg-carbon p-3"
            >
              {draft.body ? (
                <>
                  <h2 className="text-sm font-medium">
                    AI draft{stale && " (for an earlier message)"}
                  </h2>
                  <p className="text-sm wrap-anywhere whitespace-pre-wrap">
                    {draft.body}
                  </p>
                  {draft.sources.length > 0 && (
                    <SourceLinks sources={draft.sources} />
                  )}
                  <Button
                    type="button"
                    size="sm"
                    onClick={() => fill(draft.body!)}
                  >
                    Use draft
                  </Button>
                </>
              ) : (
                <p className="text-sm">
                  {draft.status === "Sent"
                    ? "The AI assistant answered the Customer."
                    : `No draft: ${draft.reason ?? "no matching Articles."}`}
                </p>
              )}
            </section>
          )}
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={suggesting || pending}
            onClick={suggest}
          >
            {suggesting ? "Drafting…" : draft ? "Regenerate" : "Suggest reply"}
          </Button>
          <Quota noun="suggestions" />
          {!draft &&
            sources &&
            (sources.length > 0 ? (
              <SourceLinks sources={sources} />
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

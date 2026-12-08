import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState, type ChangeEvent, type FormEvent } from "react";
import { Link } from "react-router";
import { api } from "@/api/client";
import { AdminHeading } from "@/components/AdminHeading";
import { errorMessages } from "@/auth";
import { FormErrors } from "@/components/AuthCard";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Skeleton } from "@/components/ui/skeleton";
import { Textarea } from "@/components/ui/textarea";

export default function KnowledgeBase() {
  const queryClient = useQueryClient();
  const [title, setTitle] = useState("");
  const [body, setBody] = useState("");
  const [isPublic, setIsPublic] = useState(false);
  const [errors, setErrors] = useState<string[]>([]);
  const articles = useQuery({
    queryKey: ["admin-kb"],
    queryFn: async () => {
      const { data } = await api.GET("/api/admin/kb");
      if (!data) throw new Error("Could not load articles");
      return data;
    },
    // The worker embeds in the background: keep looking while any Article is waiting.
    refetchInterval: (q) =>
      q.state.data?.some((a) => a.status === "Pending") ? 3000 : false,
  });
  const refresh = () =>
    queryClient.invalidateQueries({ queryKey: ["admin-kb"] });

  async function pickFile(e: ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    setBody(await file.text());
    if (!title) setTitle(file.name.replace(/\.(md|txt)$/i, ""));
  }

  async function create(e: FormEvent) {
    e.preventDefault();
    setErrors([]);
    const { error, response } = await api.POST("/api/admin/kb", {
      body: { title, body, audience: isPublic ? "Public" : "Internal" },
    });
    if (!response.ok) return setErrors(errorMessages(error));
    setTitle("");
    setBody("");
    setIsPublic(false);
    await refresh();
  }

  async function setAudience(
    id: number | string,
    audience: "Public" | "Internal"
  ) {
    setErrors([]);
    const { error, response } = await api.PUT("/api/admin/kb/{id}/audience", {
      params: { path: { id: Number(id) } },
      body: { audience },
    });
    if (!response.ok) return setErrors(errorMessages(error));
    await refresh();
  }

  async function remove(id: number | string) {
    setErrors([]);
    const { error, response } = await api.DELETE("/api/admin/kb/{id}", {
      params: { path: { id: Number(id) } },
    });
    if (!response.ok) return setErrors(errorMessages(error));
    await refresh();
  }

  return (
    <div className="flex flex-col gap-6">
      <AdminHeading>Knowledge base</AdminHeading>
      <p className="text-sm text-muted-foreground">
        Agents get suggested replies drafted from these Articles. Internal
        Articles are for staff only; Public ones may also ground AI answers to
        Customers. Don't upload anything private: staff and the public demo can
        read them.
      </p>
      <FormErrors errors={errors} />
      {articles.isPending && <Skeleton className="h-16 w-full" />}
      {articles.isError && <p role="alert">Could not load articles.</p>}
      <div className="flex flex-col gap-2">
        {articles.data?.map((a) => (
          <Card key={a.id}>
            <CardContent className="flex flex-wrap items-center justify-between gap-3">
              <div className="min-w-0">
                <Link
                  to={`/kb/${a.id}`}
                  className="font-medium wrap-anywhere underline"
                >
                  {a.title}
                </Link>
                {a.error && (
                  <p className="text-sm text-destructive">{a.error}</p>
                )}
              </div>
              <div className="flex items-center gap-2">
                <Badge
                  variant={a.status === "Failed" ? "destructive" : "secondary"}
                >
                  {a.status === "Ready"
                    ? `Ready (${a.chunks} chunks)`
                    : a.status}
                </Badge>
                <Badge variant="outline">{a.audience}</Badge>
                {a.canDelete && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() =>
                      void setAudience(
                        a.id,
                        a.audience === "Public" ? "Internal" : "Public"
                      )
                    }
                  >
                    {a.audience === "Public" ? "Make internal" : "Make public"}
                  </Button>
                )}
                {a.canDelete && (
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => {
                      if (window.confirm(`Delete "${a.title}"?`))
                        void remove(a.id);
                    }}
                  >
                    Delete
                  </Button>
                )}
              </div>
            </CardContent>
          </Card>
        ))}
      </div>
      <form onSubmit={create} className="flex flex-col gap-4">
        <h2 className="font-medium">Add an Article</h2>
        <div className="flex flex-col gap-2">
          <Label htmlFor="file">Markdown or text file (optional)</Label>
          <Input
            id="file"
            type="file"
            accept=".md,.txt,text/markdown,text/plain"
            onChange={pickFile}
          />
        </div>
        <div className="flex flex-col gap-2">
          <Label htmlFor="title">Title</Label>
          <Input
            id="title"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            maxLength={200}
            required
          />
        </div>
        <div className="flex flex-col gap-2">
          <Label htmlFor="body">Body</Label>
          <Textarea
            id="body"
            rows={10}
            value={body}
            onChange={(e) => setBody(e.target.value)}
            required
          />
        </div>
        <div className="flex items-center gap-2">
          <input
            id="public"
            type="checkbox"
            checked={isPublic}
            onChange={(e) => setIsPublic(e.target.checked)}
          />
          <Label htmlFor="public">
            Public: may also ground AI answers to Customers
          </Label>
        </div>
        <Button type="submit" className="self-start">
          Add Article
        </Button>
      </form>
    </div>
  );
}

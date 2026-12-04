import { useQuery } from "@tanstack/react-query";
import { useParams } from "react-router";
import { api } from "@/api/client";

export default function KbArticle() {
  const id = Number(useParams().id);
  const article = useQuery({
    queryKey: ["kb-article", id],
    queryFn: async () => {
      const { data } = await api.GET("/api/agent/kb/{id}", {
        params: { path: { id } },
      });
      if (!data) throw new Error("Could not load the Article");
      return data;
    },
  });
  if (article.isPending) return <p>Loading…</p>;
  if (article.isError) return <p role="alert">Could not load the Article.</p>;
  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-xl font-semibold">{article.data.title}</h1>
      {/* Plain text on purpose: Articles are untrusted, never rendered as Markdown or HTML. */}
      <p className="whitespace-pre-wrap text-sm">{article.data.body}</p>
    </div>
  );
}

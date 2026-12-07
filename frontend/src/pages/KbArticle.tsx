import { useQuery } from "@tanstack/react-query";
import { useParams } from "react-router";
import { api } from "@/api/client";
import { Skeleton } from "@/components/ui/skeleton";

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
  if (article.isPending) return <Skeleton className="h-40 w-full" />;
  if (article.isError) return <p role="alert">Could not load the Article.</p>;
  return (
    <article className="flex flex-col gap-4 border bg-card p-4 sm:p-6">
      <h1 className="border-b border-ink pb-3 text-xl font-semibold">
        {article.data.title}
      </h1>
      {/* Plain text on purpose: Articles are untrusted, never rendered as Markdown or HTML. */}
      <p className="max-w-[70ch] text-sm wrap-anywhere whitespace-pre-wrap">
        {article.data.body}
      </p>
    </article>
  );
}

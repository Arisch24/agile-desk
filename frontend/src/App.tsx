import { useQuery } from "@tanstack/react-query";
import { api } from "./api/client";

export default function App() {
  const health = useQuery({
    queryKey: ["health"],
    queryFn: async () => {
      const { data } = await api.GET("/api/health");
      if (!data) throw new Error("API unreachable");
      return data;
    },
    retry: false,
  });

  if (health.isPending) return <p>Checking API…</p>;
  if (health.isError) return <p>API unreachable</p>;
  return (
    <p>
      API {health.data.status === "Healthy" ? "healthy" : "unhealthy"} · DB{" "}
      {health.data.database ? "ok" : "down"}
    </p>
  );
}

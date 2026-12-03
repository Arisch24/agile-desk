import { useQuery } from "@tanstack/react-query";
import { api } from "./api/client";

export type Role = "Customer" | "Agent" | "Admin";

export const homeFor = (role: Role) =>
  role === "Customer" ? "/tickets" : "/queue";

// Anonymous is `null`, not an error: a 401 here just means "logged out".
export function useMe() {
  return useQuery({
    queryKey: ["me"],
    queryFn: async () => {
      const { data, response } = await api.GET("/api/auth/me");
      if (response.status === 401) return null;
      if (!data) throw new Error("Could not load session");
      return { ...data, role: data.role as Role };
    },
    retry: false,
    staleTime: Infinity,
  });
}

// Flattens an ASP.NET ProblemDetails / ValidationProblem body into messages.
export function errorMessages(error: unknown): string[] {
  const e = error as
    | { errors?: Record<string, string[]>; detail?: string; title?: string }
    | undefined;
  if (e?.errors) return Object.values(e.errors).flat();
  return [e?.detail ?? e?.title ?? "Something went wrong."];
}

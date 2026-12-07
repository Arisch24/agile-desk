import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { useNavigate } from "react-router";
import { api } from "@/api/client";
import { errorMessages } from "@/auth";

export function useDemoAccounts() {
  return useQuery({
    queryKey: ["demo-accounts"],
    queryFn: async () => {
      const { data } = await api.GET("/api/auth/demo-accounts");
      // Throw on failure so a refetch error keeps the list instead of caching "no accounts".
      if (!data) throw new Error("Could not load demo accounts");
      return data;
    },
    staleTime: Infinity, // static config
  });
}

// Signs in and lands on the account's home. Shared by the login form and the demo buttons.
export function useSignIn() {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const [errors, setErrors] = useState<string[]>([]);
  const [pending, setPending] = useState<string | null>(null);

  async function signIn(email: string, password: string, to = "/") {
    setPending(email);
    setErrors([]);
    const { error, response } = await api.POST("/api/auth/login", {
      body: { email, password },
    });
    // An empty error body (204/429) comes back as error === undefined, so check the status.
    if (!response.ok) {
      setErrors(errorMessages(error));
      setPending(null);
      return;
    }
    await queryClient.invalidateQueries({ queryKey: ["me"] });
    navigate(to);
  }

  return { signIn, errors, pending };
}

import { useQueryClient } from "@tanstack/react-query";
import { Outlet, useNavigate } from "react-router";
import { api } from "./api/client";
import { useMe } from "./auth";
import { Button } from "@/components/ui/button";

export default function Layout() {
  const me = useMe();
  const queryClient = useQueryClient();
  const navigate = useNavigate();

  async function logout() {
    await api.POST("/api/auth/logout");
    await queryClient.invalidateQueries({ queryKey: ["me"] });
    navigate("/login");
  }

  return (
    <div className="min-h-screen">
      <header className="flex items-center justify-between border-b px-6 py-3">
        <span className="font-semibold">Agile Desk</span>
        {me.data && (
          <div className="flex items-center gap-3 text-sm">
            <span>
              {me.data.displayName} · {me.data.role}
            </span>
            <Button variant="outline" size="sm" onClick={logout}>
              Log out
            </Button>
          </div>
        )}
      </header>
      <main className="mx-auto max-w-3xl p-6">
        <Outlet />
      </main>
    </div>
  );
}

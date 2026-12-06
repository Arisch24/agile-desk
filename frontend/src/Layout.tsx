import { useQueryClient } from "@tanstack/react-query";
import { Link, Outlet, useNavigate } from "react-router";
import { api } from "./api/client";
import { useMe } from "./auth";
import { useLiveUpdates } from "@/live";
import { Avatar, AvatarFallback } from "@/components/ui/avatar";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuGroup,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";

const initials = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0].toUpperCase())
    .join("");

export default function Layout() {
  const me = useMe();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  useLiveUpdates(!!me.data);

  async function logout() {
    await api.POST("/api/auth/logout");
    await queryClient.invalidateQueries({ queryKey: ["me"] });
    navigate("/login");
  }

  return (
    <div className="min-h-screen">
      <header className="flex h-14 items-center justify-between border-b px-4 sm:px-6">
        <Link to="/" className="font-heading font-semibold tracking-tight">
          Agile Desk
        </Link>
        {me.data && (
          <div className="flex items-center gap-2">
            <Badge variant="secondary">{me.data.role}</Badge>
            <DropdownMenu>
              <DropdownMenuTrigger
                render={
                  <Button
                    variant="ghost"
                    className="gap-2 px-2"
                    aria-label="Account menu"
                  />
                }
              >
                <Avatar size="sm">
                  <AvatarFallback>
                    {initials(me.data.displayName)}
                  </AvatarFallback>
                </Avatar>
                <span className="hidden max-w-40 truncate sm:inline">
                  {me.data.displayName}
                </span>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" className="w-60">
                <DropdownMenuGroup>
                  <DropdownMenuLabel className="flex flex-col gap-0.5">
                    <span className="truncate text-sm font-medium text-foreground">
                      {me.data.displayName}
                    </span>
                    <span className="truncate text-xs">{me.data.email}</span>
                    <span className="text-xs">{me.data.role}</span>
                  </DropdownMenuLabel>
                </DropdownMenuGroup>
                <DropdownMenuSeparator />
                {me.data.role === "Admin" && (
                  <>
                    <DropdownMenuItem render={<Link to="/staff" />}>
                      Staff
                    </DropdownMenuItem>
                    <DropdownMenuItem render={<Link to="/kb" />}>
                      Knowledge base
                    </DropdownMenuItem>
                    {!me.data.isDemo && (
                      <DropdownMenuItem render={<Link to="/settings" />}>
                        Settings
                      </DropdownMenuItem>
                    )}
                  </>
                )}
                <DropdownMenuItem onClick={logout}>Log out</DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        )}
      </header>
      <main className="mx-auto max-w-3xl p-4 sm:p-6">
        <Outlet />
      </main>
    </div>
  );
}

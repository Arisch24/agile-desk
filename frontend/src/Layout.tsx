import { useQueryClient } from "@tanstack/react-query";
import { Link, NavLink, Outlet, useNavigate } from "react-router";
import { api } from "./api/client";
import { useMe, type Role } from "./auth";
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

const nav: Record<Role, [to: string, label: string][]> = {
  Customer: [["/tickets", "My Tickets"]],
  Agent: [["/queue", "Queue"]],
  Admin: [
    ["/queue", "Queue"],
    ["/kb", "Knowledge base"],
    ["/staff", "Staff"],
    ["/settings", "Settings"],
  ],
};

export default function Layout() {
  const me = useMe();
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const live = useLiveUpdates(!!me.data);
  const links = me.data ? nav[me.data.role] : [];

  async function logout() {
    await api.POST("/api/auth/logout");
    await queryClient.invalidateQueries({ queryKey: ["me"] });
    navigate("/login");
  }

  return (
    <div className="min-h-screen">
      <header className="bg-ink text-background">
        <div className="mx-auto flex h-14 max-w-6xl items-center gap-6 px-4 sm:px-6">
          <Link to="/" className="font-heading font-semibold tracking-tight">
            Agile Desk
          </Link>
          <nav aria-label="Main" className="hidden gap-1 self-stretch sm:flex">
            {links.map(([to, label]) => (
              <NavLink
                key={to}
                to={to}
                className="flex items-center border-b-2 border-transparent px-2 text-sm text-background/80 outline-offset-[-4px] hover:text-background focus-visible:outline-2 focus-visible:outline-background aria-[current=page]:border-carbon aria-[current=page]:text-background"
              >
                {label}
              </NavLink>
            ))}
          </nav>
          {me.data && (
            <div className="ml-auto flex items-center gap-3">
              {live && (
                <span role="status" className="text-xs text-background/80">
                  {live === "connected"
                    ? "Live"
                    : live === "reconnecting"
                      ? "Reconnecting…"
                      : "Offline"}
                </span>
              )}
              <Badge
                variant="outline"
                className={
                  me.data.role === "Admin"
                    ? "border-copy-pink bg-copy-pink text-ink"
                    : "border-background/60 text-background"
                }
              >
                {me.data.role}
              </Badge>
              <DropdownMenu>
                <DropdownMenuTrigger
                  render={
                    <Button
                      variant="ghost"
                      className="gap-2 px-2 text-background hover:bg-background/10 hover:text-background aria-expanded:bg-background/10 aria-expanded:text-background"
                      aria-label="Account menu"
                    />
                  }
                >
                  <Avatar size="sm">
                    <AvatarFallback className="text-ink">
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
                  <div className="sm:hidden">
                    {links.map(([to, label]) => (
                      <DropdownMenuItem key={to} render={<Link to={to} />}>
                        {label}
                      </DropdownMenuItem>
                    ))}
                  </div>
                  <DropdownMenuItem onClick={logout}>Log out</DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
          )}
        </div>
      </header>
      <main className="mx-auto grid max-w-6xl grid-cols-12 p-4 sm:p-6">
        <div className="col-span-12 min-w-0 lg:col-span-10 lg:col-start-2">
          <Outlet />
        </div>
      </main>
    </div>
  );
}

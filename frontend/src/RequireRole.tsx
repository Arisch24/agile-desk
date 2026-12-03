import { Navigate, Outlet } from "react-router";
import { PageLoading } from "./components/PageLoading";
import { homeFor, useMe, type Role } from "./auth";

// Anonymous -> /login; wrong Role -> that Role's own home.
export default function RequireRole({ roles }: { roles: Role[] }) {
  const me = useMe();
  if (me.isPending) return <PageLoading />;
  if (!me.data) return <Navigate to="/login" replace />;
  if (!roles.includes(me.data.role))
    return <Navigate to={homeFor(me.data.role)} replace />;
  return <Outlet />;
}

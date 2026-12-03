import { Navigate, Route, Routes } from "react-router";
import { PageLoading } from "./components/PageLoading";
import Layout from "./Layout";
import RequireRole from "./RequireRole";
import { homeFor, useMe } from "./auth";
import Login from "./pages/Login";
import Signup from "./pages/Signup";

function Home() {
  const me = useMe();
  if (me.isPending) return <PageLoading />;
  return <Navigate to={me.data ? homeFor(me.data.role) : "/login"} replace />;
}

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Home />} />
        <Route path="login" element={<Login />} />
        <Route path="signup" element={<Signup />} />
        <Route element={<RequireRole roles={["Customer"]} />}>
          <Route path="tickets" element={<p>My Tickets (coming in #4)</p>} />
        </Route>
        <Route element={<RequireRole roles={["Agent", "Admin"]} />}>
          <Route path="queue" element={<p>Queue (coming in #5)</p>} />
        </Route>
      </Route>
    </Routes>
  );
}

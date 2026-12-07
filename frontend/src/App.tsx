import { Navigate, Route, Routes } from "react-router";
import { PageLoading } from "./components/PageLoading";
import Layout from "./Layout";
import RequireRole from "./RequireRole";
import { homeFor, useMe } from "./auth";
import AgentTicketPage from "./pages/AgentTicketPage";
import Landing from "./pages/Landing";
import Login from "./pages/Login";
import MyTickets from "./pages/MyTickets";
import NewTicket from "./pages/NewTicket";
import Queue from "./pages/Queue";
import KbArticle from "./pages/KbArticle";
import KnowledgeBase from "./pages/KnowledgeBase";
import Settings from "./pages/Settings";
import Staff from "./pages/Staff";
import Signup from "./pages/Signup";
import TicketPage from "./pages/TicketPage";

function Home() {
  const me = useMe();
  if (me.isPending) return <PageLoading />;
  if (me.data) return <Navigate to={homeFor(me.data.role)} replace />;
  return <Landing />;
}

export default function App() {
  return (
    <Routes>
      {/* Public front page, outside the app shell. */}
      <Route index element={<Home />} />
      <Route element={<Layout />}>
        <Route path="login" element={<Login />} />
        <Route path="signup" element={<Signup />} />
        <Route element={<RequireRole roles={["Customer"]} />}>
          <Route path="tickets" element={<MyTickets />} />
          <Route path="tickets/new" element={<NewTicket />} />
          <Route path="tickets/:id" element={<TicketPage />} />
        </Route>
        <Route element={<RequireRole roles={["Agent", "Admin"]} />}>
          <Route path="queue" element={<Queue />} />
          <Route path="queue/:id" element={<AgentTicketPage />} />
          <Route path="kb/:id" element={<KbArticle />} />
        </Route>
        <Route element={<RequireRole roles={["Admin"]} />}>
          <Route path="staff" element={<Staff />} />
          <Route path="kb" element={<KnowledgeBase />} />
          <Route path="settings" element={<Settings />} />
        </Route>
      </Route>
    </Routes>
  );
}

import { Navigate, Outlet, useOutletContext } from "react-router";
import { useAppSelector } from "@/app/hooks";
import type { Role } from "@/features/session/roles";

/** Draws the routes under it for the roles it allows. It hands on what the page above it gives its tabs. */
export function RoleGate({ allow }: { allow: Role[] }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const context = useOutletContext();
  if (!role) {
    return null;
  }
  if (!allow.includes(role as Role)) {
    return <Navigate to="/forbidden" replace />;
  }

  return <Outlet context={context} />;
}

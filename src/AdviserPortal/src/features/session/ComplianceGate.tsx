import { Navigate, Outlet } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { holdsCompliancePermissions } from "@/features/session/roles";

/**
 * compliance-role R24 and adviser-portal-due-diligence-screening "Routes": a route for a holder of the compliance
 * permissions, as `GET /users/me` says, whatever the role. Anyone else sees `/forbidden`.
 */
export function ComplianceGate() {
  const me = useAppSelector((state) => state.session.currentUser);
  if (!me?.role) {
    return null;
  }
  if (!holdsCompliancePermissions(me)) {
    return <Navigate to="/forbidden" replace />;
  }
  return <Outlet />;
}

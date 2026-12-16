import { Navigate } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted } from "@/components/portal";
import { canAccessDashboard, isComplianceOfficer } from "@/features/session/roles";

export function HomePage() {
  const role = useAppSelector((state) => state.session.currentUser?.role);

  if (!role) {
    return <Muted>Loading session…</Muted>;
  }

  if (canAccessDashboard(role)) {
    return <Navigate to="/dashboard" replace />;
  }

  // compliance-role R23: a ComplianceOfficer has no Dashboard and lands on the Customers.
  if (isComplianceOfficer(role)) {
    return <Navigate to="/customers" replace />;
  }

  return <Navigate to="/profile" replace />;
}

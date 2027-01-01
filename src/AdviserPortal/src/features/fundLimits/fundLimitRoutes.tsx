import type { RouteObject } from "react-router";
import { FundLimitsPage } from "@/features/fundLimits/FundLimitsPage";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/** adviser-portal-fund-limits "Routes": the funds of the firm and the state of their limits. No Adviser (FL1). */
export const fundLimitsRoute: RouteObject = {
  path: "/fund-limits",
  element: <RoleGate allow={[roles.tenantAdmin, roles.complianceOfficer]} />,
  children: [{ index: true, element: <FundLimitsPage /> }],
};

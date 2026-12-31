import type { RouteObject } from "react-router";
import { FundTaxListPage } from "@/features/fundTax/FundTaxListPage";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/** adviser-portal-fund-income "Routes": the funds of the firm and the state of their tax. No Adviser (FI3). */
export const fundTaxListRoute: RouteObject = {
  path: "/fund-tax",
  element: <RoleGate allow={[roles.tenantAdmin, roles.complianceOfficer]} />,
  children: [{ index: true, element: <FundTaxListPage /> }],
};

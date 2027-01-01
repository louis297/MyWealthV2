import type { RouteObject } from "react-router";
import { FundUpdatesLandingPage } from "@/features/fundUpdates/FundUpdatesLandingPage";
import { ReleasedFundUpdatesPage } from "@/features/fundUpdates/ReleasedFundUpdatesPage";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/** adviser-portal-fund-update "Routes": the funds of the firm and their fund updates, for the three roles (UP3). */
export const fundUpdatesRoute: RouteObject = {
  path: "/fund-updates",
  element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
  children: [
    { index: true, element: <FundUpdatesLandingPage /> },
    { path: ":managedFundId", element: <ReleasedFundUpdatesPage /> },
  ],
};

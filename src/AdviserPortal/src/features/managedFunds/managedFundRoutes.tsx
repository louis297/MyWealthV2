import type { RouteObject } from "react-router";
import { FundOverviewTab } from "@/features/managedFunds/FundOverviewTab";
import { EditManagedFundForm, NewManagedFundPage } from "@/features/managedFunds/ManagedFundFormPage";
import { ManagedFundPage } from "@/features/managedFunds/ManagedFundPage";
import { ManagedFundsPage } from "@/features/managedFunds/ManagedFundsPage";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/**
 * adviser-portal-managed-funds "Routes": the funds of the firm and the page of one. A form is the TenantAdmin's. Every page
 * of a fund stands under its header and its tabs (adviser-portal-page-structure PS37).
 */
export const managedFundRoutes: RouteObject = {
  path: "/managed-funds",
  element: <RoleGate allow={[roles.tenantAdmin, roles.complianceOfficer]} />,
  children: [
    { index: true, element: <ManagedFundsPage /> },
    { element: <RoleGate allow={[roles.tenantAdmin]} />, children: [{ path: "new", element: <NewManagedFundPage /> }] },
    {
      path: ":id",
      element: <ManagedFundPage />,
      children: [
        { index: true, element: <FundOverviewTab /> },
        { element: <RoleGate allow={[roles.tenantAdmin]} />, children: [{ path: "edit", element: <EditManagedFundForm /> }] },
      ],
    },
  ],
};

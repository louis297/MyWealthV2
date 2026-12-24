import type { RouteObject } from "react-router";
import { DisclosureStatementPage } from "@/features/disclosure/DisclosureStatementPage";
import { DisclosureStatementVersionPage } from "@/features/disclosure/DisclosureStatementVersionPage";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/** adviser-portal-disclosure "Routes": the firm's statement, for the three roles that read it. */
export const disclosureStatementRoute: RouteObject = {
  path: "/disclosure-statement",
  element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
  children: [
    { index: true, element: <DisclosureStatementPage /> },
    { path: "versions/:number", element: <DisclosureStatementVersionPage /> },
  ],
};

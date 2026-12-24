import type { RouteObject } from "react-router";
import { AdviserStatementFormPage } from "@/features/disclosure/AdviserStatementFormPage";
import { AdviserStatementVersionPage } from "@/features/disclosure/AdviserStatementVersionPage";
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

/** adviser-portal-disclosure "Routes": the statement about one Adviser, under `/advisers`, for a TenantAdmin. */
export const adviserStatementRoutes: RouteObject[] = [
  { path: ":id/statement/new", element: <AdviserStatementFormPage /> },
  { path: ":id/statement/versions/:number", element: <AdviserStatementVersionPage /> },
];

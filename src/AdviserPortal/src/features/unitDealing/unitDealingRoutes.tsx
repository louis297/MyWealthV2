import type { RouteObject } from "react-router";
import { ApplicationFormPage } from "@/features/unitDealing/ApplicationFormPage";
import { DealingInstructionPage } from "@/features/unitDealing/DealingInstructionPage";
import { DealingInstructionsPage } from "@/features/unitDealing/DealingInstructionsPage";
import { RedemptionFormPage } from "@/features/unitDealing/RedemptionFormPage";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/** adviser-portal-fund-dealing "Routes": the two forms, under the header of the account. */
export const accountDealingRoutes: RouteObject[] = [
  {
    element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
    children: [
      { path: "apply", element: <ApplicationFormPage /> },
      { path: "redeem", element: <RedemptionFormPage /> },
    ],
  },
];

/** The list of the instructions and the page of one. */
export const dealingInstructionRoutes: RouteObject = {
  path: "/dealing-instructions",
  element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
  children: [
    { index: true, element: <DealingInstructionsPage /> },
    { path: ":id", element: <DealingInstructionPage /> },
  ],
};

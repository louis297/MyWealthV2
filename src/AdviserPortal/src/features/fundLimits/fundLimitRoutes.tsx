import type { RouteObject } from "react-router";
import { FundLimitsOfFundPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import { FundLimitsPage } from "@/features/fundLimits/FundLimitsPage";
import { LimitBreachAssessmentFormPage } from "@/features/fundLimits/LimitBreachAssessmentFormPage";
import { LimitBreachesTab } from "@/features/fundLimits/LimitBreachesTab";
import { LimitBreachFormPage } from "@/features/fundLimits/LimitBreachFormPage";
import { LimitBreachPage } from "@/features/fundLimits/LimitBreachPage";
import { LimitCheckPage } from "@/features/fundLimits/LimitCheckPage";
import { LimitChecksTab } from "@/features/fundLimits/LimitChecksTab";
import { PieRequirementsTab } from "@/features/fundLimits/PieRequirementsTab";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/** adviser-portal-fund-limits "Routes": the funds of the firm and the state of their limits. No Adviser (FL1). */
export const fundLimitsRoute: RouteObject = {
  path: "/fund-limits",
  element: <RoleGate allow={[roles.tenantAdmin, roles.complianceOfficer]} />,
  children: [{ index: true, element: <FundLimitsPage /> }],
};

/**
 * The limits of one fund, beside the page of the fund under `/managed-funds` and behind its gate, so that they are not drawn under the
 * header and the tabs of that page (FL4; adviser-portal-page-structure PS40).
 */
export const limitsOfFundRoute: RouteObject = {
  path: ":id/limits",
  element: <FundLimitsOfFundPage />,
  children: [
    { index: true, element: <LimitBreachesTab /> },
    { path: "breaches/:breachId", element: <LimitBreachPage /> },
    { path: "checks", element: <LimitChecksTab /> },
    { path: "checks/:date", element: <LimitCheckPage /> },
    { path: "pie-requirements", element: <PieRequirementsTab /> },
    {
      element: <RoleGate allow={[roles.tenantAdmin]} />,
      children: [
        { path: "breaches/new", element: <LimitBreachFormPage /> },
        { path: "breaches/:breachId/assess", element: <LimitBreachAssessmentFormPage /> },
      ],
    },
  ],
};

import type { RouteObject } from "react-router";
import { FundReturnsTab } from "@/features/fundUpdates/FundReturnsTab";
import { FundUpdatesLandingPage } from "@/features/fundUpdates/FundUpdatesLandingPage";
import { FundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { FundUpdateTextsFormPage } from "@/features/fundUpdates/FundUpdateTextsFormPage";
import { FundUpdateTextsTab } from "@/features/fundUpdates/FundUpdateTextsTab";
import { QuarterEndPage } from "@/features/fundUpdates/QuarterEndPage";
import { QuarterEndsTab } from "@/features/fundUpdates/QuarterEndsTab";
import { ReleasedFundUpdatesPage } from "@/features/fundUpdates/ReleasedFundUpdatesPage";
import { TargetMixFormPage } from "@/features/fundUpdates/TargetMixFormPage";
import { TargetMixTab } from "@/features/fundUpdates/TargetMixTab";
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

/**
 * The fund updates of one fund, beside the page of the fund under `/managed-funds` and behind its gate, so that they are not drawn under
 * the header and the tabs of that page (UP8). A path that is none of the tabs is read as a quarter end.
 */
export const updatesOfFundRoute: RouteObject = {
  path: ":id/fund-updates",
  element: <FundUpdatesPage />,
  children: [
    { index: true, element: <QuarterEndsTab /> },
    { path: ":quarterEnd", element: <QuarterEndPage /> },
    { path: "returns", element: <FundReturnsTab /> },
    { path: "texts", element: <FundUpdateTextsTab /> },
    { path: "target-mix", element: <TargetMixTab /> },
    {
      element: <RoleGate allow={[roles.tenantAdmin]} />,
      children: [
        { path: "texts/edit", element: <FundUpdateTextsFormPage /> },
        { path: "target-mix/new", element: <TargetMixFormPage /> },
        { path: "target-mix/:mixId/edit", element: <TargetMixFormPage /> },
      ],
    },
  ],
};

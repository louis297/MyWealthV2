import type { RouteObject } from "react-router";
import { FundIncomePage } from "@/features/fundTax/FundIncomePage";
import { FundIncomeTab } from "@/features/fundTax/FundIncomeTab";
import { FundTaxListPage } from "@/features/fundTax/FundTaxListPage";
import { FundTaxOverviewTab } from "@/features/fundTax/FundTaxOverviewTab";
import { FundTaxPage } from "@/features/fundTax/FundTaxPage";
import { FundTaxSettingsFormPage } from "@/features/fundTax/FundTaxSettingsFormPage";
import { RoleGate } from "@/features/session/RoleGate";
import { roles } from "@/features/session/roles";

/** adviser-portal-fund-income "Routes": the funds of the firm and the state of their tax. No Adviser (FI3). */
export const fundTaxListRoute: RouteObject = {
  path: "/fund-tax",
  element: <RoleGate allow={[roles.tenantAdmin, roles.complianceOfficer]} />,
  children: [{ index: true, element: <FundTaxListPage /> }],
};

/**
 * The tax of one fund, beside the page of the fund under `/managed-funds` and behind its gate, so that it is not drawn under the
 * header and the tabs of that page (FI6).
 */
export const taxOfFundRoute: RouteObject = {
  path: ":id/tax",
  element: <FundTaxPage />,
  children: [
    { index: true, element: <FundTaxOverviewTab /> },
    { path: "income", element: <FundIncomeTab /> },
    { path: "income/:date", element: <FundIncomePage /> },
    {
      element: <RoleGate allow={[roles.tenantAdmin]} />,
      children: [
        { path: "settings/new", element: <FundTaxSettingsFormPage key="new" /> },
        { path: "settings/edit", element: <FundTaxSettingsFormPage key="edit" edit /> },
      ],
    },
  ],
};

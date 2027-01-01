import type { RouteObject } from "react-router";
import { FundAttributionPage } from "@/features/fundTax/FundAttributionPage";
import { FundAttributionsTab } from "@/features/fundTax/FundAttributionsTab";
import { FundIncomePage } from "@/features/fundTax/FundIncomePage";
import { FundIncomeTab } from "@/features/fundTax/FundIncomeTab";
import { FundTaxListPage } from "@/features/fundTax/FundTaxListPage";
import { FundTaxOverviewTab } from "@/features/fundTax/FundTaxOverviewTab";
import { FundTaxPage } from "@/features/fundTax/FundTaxPage";
import { FundTaxQuarterPage } from "@/features/fundTax/FundTaxQuarterPage";
import { FundTaxQuartersTab } from "@/features/fundTax/FundTaxQuartersTab";
import { FundTaxSettingsFormPage } from "@/features/fundTax/FundTaxSettingsFormPage";
import { FundTaxYearPage } from "@/features/fundTax/FundTaxYearPage";
import { FundTaxYearsTab } from "@/features/fundTax/FundTaxYearsTab";
import { RecordFundTaxPaymentPage } from "@/features/fundTax/RecordFundTaxPaymentPage";
import { UnitHolderTaxTab } from "@/features/fundTax/UnitHolderTaxTab";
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
    // adviser-portal-fund-tax "Routes".
    { path: "attributions", element: <FundAttributionsTab /> },
    { path: "attributions/:date", element: <FundAttributionPage /> },
    { path: "quarters", element: <FundTaxQuartersTab /> },
    { path: "quarters/:quarterId", element: <FundTaxQuarterPage /> },
    { path: "unit-holders", element: <UnitHolderTaxTab /> },
    // adviser-portal-fund-tax-statements "Routes".
    { path: "years", element: <FundTaxYearsTab /> },
    { path: "years/:taxYear", element: <FundTaxYearPage /> },
    {
      element: <RoleGate allow={[roles.tenantAdmin]} />,
      children: [
        { path: "settings/new", element: <FundTaxSettingsFormPage key="new" /> },
        { path: "settings/edit", element: <FundTaxSettingsFormPage key="edit" edit /> },
        { path: "quarters/:quarterId/record-payment", element: <RecordFundTaxPaymentPage /> },
      ],
    },
  ],
};

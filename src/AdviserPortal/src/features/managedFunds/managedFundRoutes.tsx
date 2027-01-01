import type { RouteObject } from "react-router";
import { FundChargeAccrualsPage } from "@/features/fundCharges/FundChargeAccrualsPage";
import { FundChargePaymentPage } from "@/features/fundCharges/FundChargePaymentPage";
import { FundChargesTab } from "@/features/fundCharges/FundChargesTab";
import { FundExpenseFormPage } from "@/features/fundCharges/FundExpenseFormPage";
import { FundExpensePage } from "@/features/fundCharges/FundExpensePage";
import { ManagementFeeRateFormPage } from "@/features/fundCharges/ManagementFeeRateFormPage";
import { limitsOfFundRoute } from "@/features/fundLimits/fundLimitRoutes";
import { taxOfFundRoute } from "@/features/fundTax/fundTaxRoutes";
import { updatesOfFundRoute } from "@/features/fundUpdates/fundUpdateRoutes";
import { DealingSettlementPage } from "@/features/managedFunds/DealingSettlementPage";
import { FundDealingTab } from "@/features/managedFunds/FundDealingTab";
import { FundOverviewTab } from "@/features/managedFunds/FundOverviewTab";
import { FundSettingsTab } from "@/features/managedFunds/FundSettingsTab";
import { FundValuationPage } from "@/features/managedFunds/FundValuationPage";
import { FundValuationsTab } from "@/features/managedFunds/FundValuationsTab";
import { EditManagedFundForm, NewManagedFundPage } from "@/features/managedFunds/ManagedFundFormPage";
import { ManagedFundPage } from "@/features/managedFunds/ManagedFundPage";
import { ManagedFundsPage } from "@/features/managedFunds/ManagedFundsPage";
import { PricingSettingsFormPage } from "@/features/managedFunds/PricingSettingsFormPage";
import { UnitPricePage } from "@/features/managedFunds/UnitPricePage";
import { UnitPricesTab } from "@/features/managedFunds/UnitPricesTab";
import { UnitRegisterTab } from "@/features/managedFunds/UnitRegisterTab";
import { UnitSetupPage } from "@/features/managedFunds/UnitSetupPage";
import { PricingErrorFormPage } from "@/features/pricingErrors/PricingErrorFormPage";
import { PricingErrorPage } from "@/features/pricingErrors/PricingErrorPage";
import { PricingErrorsPage } from "@/features/pricingErrors/PricingErrorsPage";
import { PriceCheckDayPage } from "@/features/pricingErrors/PriceCheckDayPage";
import { PriceChecksPage } from "@/features/pricingErrors/PriceChecksPage";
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
    // adviser-portal-page-structure PS38 to PS40: pages of their own, not under the header and the tabs of the page of the fund.
    taxOfFundRoute,
    updatesOfFundRoute,
    limitsOfFundRoute,
    {
      path: ":id",
      element: <ManagedFundPage />,
      children: [
        { index: true, element: <FundOverviewTab /> },
        { path: "valuations", element: <FundValuationsTab /> },
        { path: "valuations/:date", element: <FundValuationPage /> },
        { path: "unit-prices", element: <UnitPricesTab /> },
        { path: "unit-prices/:date", element: <UnitPricePage /> },
        // adviser-portal-fund-pricing-errors "Routes".
        { path: "price-checks", element: <PriceChecksPage /> },
        { path: "price-checks/:date", element: <PriceCheckDayPage /> },
        { path: "pricing-errors", element: <PricingErrorsPage /> },
        { path: "pricing-errors/:errorId", element: <PricingErrorPage /> },
        { path: "register", element: <UnitRegisterTab /> },
        // adviser-portal-fund-dealing "Routes".
        { path: "dealing", element: <FundDealingTab /> },
        { path: "dealing/settlements/:settlementId", element: <DealingSettlementPage /> },
        { path: "charges", element: <FundChargesTab /> },
        { path: "charges/accruals", element: <FundChargeAccrualsPage /> },
        { path: "charges/expenses/:expenseId", element: <FundExpensePage /> },
        { path: "charges/payments/:paymentId", element: <FundChargePaymentPage /> },
        { path: "settings", element: <FundSettingsTab /> },
        {
          element: <RoleGate allow={[roles.tenantAdmin]} />,
          children: [
            { path: "edit", element: <EditManagedFundForm /> },
            { path: "unit/new", element: <UnitSetupPage /> },
            { path: "pricing-errors/new", element: <PricingErrorFormPage /> },
            { path: "pricing-errors/:errorId/edit", element: <PricingErrorFormPage /> },
            { path: "charges/expenses/new", element: <FundExpenseFormPage /> },
            { path: "charges/expenses/:expenseId/edit", element: <FundExpenseFormPage /> },
            { path: "charges/rates/new", element: <ManagementFeeRateFormPage /> },
            { path: "charges/rates/:rateId/edit", element: <ManagementFeeRateFormPage /> },
            { path: "settings/pricing/new", element: <PricingSettingsFormPage /> },
            { path: "settings/pricing/:settingsId/edit", element: <PricingSettingsFormPage /> },
          ],
        },
      ],
    },
  ],
};

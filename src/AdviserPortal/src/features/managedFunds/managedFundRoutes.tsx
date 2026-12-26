import type { RouteObject } from "react-router";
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
        { path: "valuations", element: <FundValuationsTab /> },
        { path: "valuations/:date", element: <FundValuationPage /> },
        { path: "unit-prices", element: <UnitPricesTab /> },
        { path: "unit-prices/:date", element: <UnitPricePage /> },
        { path: "register", element: <UnitRegisterTab /> },
        // adviser-portal-fund-dealing "Routes".
        { path: "dealing", element: <FundDealingTab /> },
        { path: "dealing/settlements/:settlementId", element: <DealingSettlementPage /> },
        { path: "settings", element: <FundSettingsTab /> },
        {
          element: <RoleGate allow={[roles.tenantAdmin]} />,
          children: [
            { path: "edit", element: <EditManagedFundForm /> },
            { path: "unit/new", element: <UnitSetupPage /> },
            { path: "settings/pricing/new", element: <PricingSettingsFormPage /> },
            { path: "settings/pricing/:settingsId/edit", element: <PricingSettingsFormPage /> },
          ],
        },
      ],
    },
  ],
};

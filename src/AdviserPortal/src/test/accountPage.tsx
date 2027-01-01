import { fireEvent, screen, within } from "@testing-library/react";
import type { RouteObject } from "react-router";
import {
  AccountActivityTab,
  AccountDetailPage,
  AccountHoldingsTab,
  AccountOverviewTab,
  AccountSettingsTab,
} from "@/features/accounts/AccountDetailPage";
import { AccountFundTaxPage } from "@/features/accounts/AccountFundTax";
import { AccountValuationPage } from "@/features/accountValuation/AccountValuationPage";
import { AccountAdvisoryFeePage } from "@/features/advisoryFees/AccountAdvisoryFeePage";

/**
 * adviser-portal-page-structure PS9: the account page as the router has it, its header with its tabs as children. A
 * test of a block of the account page renders this route at the address of the tab that holds the block.
 */
export const accountPageRoute: RouteObject = {
  path: "/accounts/:id",
  element: <AccountDetailPage />,
  children: [
    { index: true, element: <AccountOverviewTab /> },
    { path: "holdings", element: <AccountHoldingsTab /> },
    { path: "fund-tax", element: <AccountFundTaxPage /> },
    { path: "activity", element: <AccountActivityTab /> },
    { path: "valuation", element: <AccountValuationPage /> },
    { path: "advisory-fee", element: <AccountAdvisoryFeePage /> },
    { path: "settings", element: <AccountSettingsTab /> },
  ],
};

/** Follows the tab `name` of the account page, as a user does (PS1). */
export async function openAccountTab(name: string) {
  const tabs = await screen.findByRole("navigation", { name: "Account pages" });
  fireEvent.click(within(tabs).getByRole("link", { name }));
}

import type { RouteObject } from "react-router";
import { FundTaxListPage } from "@/features/fundTax/FundTaxListPage";

/** adviser-portal-fund-income "Routes": the funds of the firm and the state of their tax. */
export const fundTaxListRoute: RouteObject = {
  path: "/fund-tax",
  children: [{ index: true, element: <FundTaxListPage /> }],
};

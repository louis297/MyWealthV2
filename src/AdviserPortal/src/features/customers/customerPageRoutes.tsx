import type { RouteObject } from "react-router";
import {
  CustomerAccountsTab,
  CustomerBankAccountsTab,
  CustomerReportsTab,
  CustomerTaxTab,
} from "@/features/customers/CustomerDetailPage";
import { CustomerPerformanceTab } from "@/features/customers/CustomerPerformanceTab";
import { DueDiligenceRecordForm } from "@/features/dueDiligence/DueDiligenceRecordForm";
import { CustomerDueDiligenceTab } from "@/features/dueDiligence/DueDiligenceTab";
import { IdentityDocumentForm } from "@/features/dueDiligence/IdentityDocumentForm";
import { IdentityDocumentPage } from "@/features/dueDiligence/IdentityDocumentPage";
import { SubmissionPage } from "@/features/dueDiligence/SubmissionPage";
import { VerificationForm } from "@/features/dueDiligence/VerificationForm";

/**
 * adviser-portal-page-structure PS16 and adviser-portal-due-diligence "Routes": the routes under the header of a
 * Customer, `/customers/:id/…`. The pages under the tab Due diligence are here too, so that they show the header and
 * the tabs.
 */
export const customerPageRoutes: RouteObject[] = [
  { index: true, element: <CustomerAccountsTab /> },
  { path: "due-diligence", element: <CustomerDueDiligenceTab /> },
  { path: "due-diligence/edit", element: <DueDiligenceRecordForm /> },
  { path: "due-diligence/documents/new", element: <IdentityDocumentForm /> },
  { path: "due-diligence/documents/:documentId", element: <IdentityDocumentPage /> },
  { path: "due-diligence/verifications/new", element: <VerificationForm /> },
  { path: "due-diligence/submissions/:number", element: <SubmissionPage /> },
  { path: "performance", element: <CustomerPerformanceTab /> },
  { path: "tax", element: <CustomerTaxTab /> },
  { path: "bank-accounts", element: <CustomerBankAccountsTab /> },
  { path: "reports", element: <CustomerReportsTab /> },
];

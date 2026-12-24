import { Navigate, type RouteObject } from "react-router";
import { useAppSelector } from "@/app/hooks";
import {
  CustomerAccountsTab,
  CustomerBankAccountsTab,
  CustomerReportsTab,
  CustomerTaxTab,
} from "@/features/customers/CustomerDetailPage";
import { AdviceRecordFormPage } from "@/features/advice/AdviceRecordFormPage";
import { AdviceRecordPage } from "@/features/advice/AdviceRecordPage";
import { AssessmentFormPage } from "@/features/advice/AssessmentFormPage";
import { AssessmentPage } from "@/features/advice/AssessmentPage";
import { AdviceReviewPage } from "@/features/adviceReview/AdviceReviewPage";
import { CustomerAdviceTab } from "@/features/advice/CustomerAdviceTab";
import { FactFindFormPage } from "@/features/advice/FactFindFormPage";
import { FactFindVersionPage } from "@/features/advice/FactFindVersionPage";
import { CustomerDisclosurePage } from "@/features/disclosure/CustomerDisclosurePage";
import { DisclosureLineFormPage } from "@/features/disclosure/DisclosureLineFormPage";
import { DisclosureLinePage } from "@/features/disclosure/DisclosureLinePage";
import { CustomerPerformanceTab } from "@/features/customers/CustomerPerformanceTab";
import { DueDiligenceRecordForm } from "@/features/dueDiligence/DueDiligenceRecordForm";
import { CustomerDueDiligenceTab } from "@/features/dueDiligence/DueDiligenceTab";
import { IdentityCheckForm } from "@/features/dueDiligence/IdentityCheckForm";
import { IdentityDocumentForm } from "@/features/dueDiligence/IdentityDocumentForm";
import { IdentityDocumentPage } from "@/features/dueDiligence/IdentityDocumentPage";
import { LinkForm } from "@/features/dueDiligence/LinkForm";
import { RelianceReceiptForm } from "@/features/dueDiligence/RelianceReceiptForm";
import { PartyForm } from "@/features/dueDiligence/PartyForm";
import { PartyPage } from "@/features/dueDiligence/PartyPage";
import { SubmissionPage } from "@/features/dueDiligence/SubmissionPage";
import { VerificationForm } from "@/features/dueDiligence/VerificationForm";
import { OwnSearchForm } from "@/features/screening/OwnSearchForm";
import { ReviewPage } from "@/features/review/ReviewPage";
import { ScreeningPage } from "@/features/screening/ScreeningPage";
import { RoleGate } from "@/features/session/RoleGate";
import { isComplianceOfficer, roles } from "@/features/session/roles";

/** compliance-role R23: `/customers/:id` opens the tab Accounts, and for a ComplianceOfficer the tab Due diligence. */
function CustomerIndexTab() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  if (isComplianceOfficer(role)) {
    return <Navigate to="due-diligence" replace />;
  }
  return <CustomerAccountsTab />;
}

/**
 * adviser-portal-compliance-officer-accounts CO1: the address of the tab Accounts for a ComplianceOfficer, whose first
 * tab is Due diligence. For a TenantAdmin and an Adviser it opens `/customers/:id`, the address they know (PS4).
 */
function CustomerAccountsRoute() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  if (isComplianceOfficer(role)) {
    return <CustomerAccountsTab />;
  }
  return <Navigate to=".." replace />;
}

/**
 * adviser-portal-page-structure PS16 and adviser-portal-due-diligence "Routes": the routes under the header of a
 * Customer, `/customers/:id/…`. The pages under the tab Due diligence are here too, so that they show the header and
 * the tabs.
 */
export const customerPageRoutes: RouteObject[] = [
  { index: true, element: <CustomerIndexTab /> },
  { path: "accounts", element: <CustomerAccountsRoute /> },
  // adviser-portal-compliance-officer-accounts CO2: the tab Bank accounts, read only for a ComplianceOfficer.
  { path: "bank-accounts", element: <CustomerBankAccountsTab /> },
  { path: "due-diligence", element: <CustomerDueDiligenceTab /> },
  { path: "due-diligence/edit", element: <DueDiligenceRecordForm /> },
  { path: "due-diligence/documents/new", element: <IdentityDocumentForm /> },
  { path: "due-diligence/documents/:documentId", element: <IdentityDocumentPage /> },
  { path: "due-diligence/verifications/new", element: <VerificationForm /> },
  { path: "due-diligence/identity-checks/new", element: <IdentityCheckForm /> },
  { path: "due-diligence/verifications/:verificationId/link", element: <LinkForm /> },
  { path: "due-diligence/verifications/:verificationId/records", element: <RelianceReceiptForm /> },
  { path: "due-diligence/submissions/:number", element: <SubmissionPage /> },
  { path: "due-diligence/screening", element: <ScreeningPage /> },
  { path: "due-diligence/parties/:partyId/screenings/new", element: <OwnSearchForm /> },
  { path: "due-diligence/parties/new", element: <PartyForm /> },
  { path: "due-diligence/parties/:partyId", element: <PartyPage /> },
  { path: "due-diligence/parties/:partyId/edit", element: <PartyForm /> },
  { path: "due-diligence/review", element: <ReviewPage /> },
  // adviser-portal-advice "Routes": a ComplianceOfficer reads the tab and the page of an assessment; the two forms say
  // so to the role and send no call.
  { path: "advice", element: <CustomerAdviceTab /> },
  { path: "advice/review", element: <AdviceReviewPage /> },
  { path: "advice/fact-find/edit", element: <FactFindFormPage /> },
  { path: "advice/fact-find/versions/:number", element: <FactFindVersionPage /> },
  { path: "advice/risk-profile/new", element: <AssessmentFormPage /> },
  { path: "advice/risk-profile/assessments/:assessmentId", element: <AssessmentPage /> },
  { path: "advice/records/new", element: <AdviceRecordFormPage /> },
  { path: "advice/records/:recordId", element: <AdviceRecordPage /> },
  { path: "advice/records/:recordId/edit", element: <AdviceRecordFormPage /> },
  // adviser-portal-disclosure "Routes": as the pages above.
  { path: "advice/disclosure", element: <CustomerDisclosurePage /> },
  { path: "advice/disclosure/new", element: <DisclosureLineFormPage /> },
  { path: "advice/disclosure/:disclosureId", element: <DisclosureLinePage /> },
  {
    // compliance-role R23: the tabs other than Due diligence, Accounts and Bank accounts are the TenantAdmin's and the
    // Adviser's (adviser-portal-compliance-officer-accounts point 3).
    element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
    children: [
      { path: "performance", element: <CustomerPerformanceTab /> },
      { path: "tax", element: <CustomerTaxTab /> },
      { path: "reports", element: <CustomerReportsTab /> },
    ],
  },
];

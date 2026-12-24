import { createBrowserRouter, type RouteObject } from "react-router";
import { AccountDetailPage } from "@/features/accounts/AccountDetailPage";
import { AccountsListPage } from "@/features/accounts/AccountsListPage";
import { AccountValuationPage } from "@/features/accounts/AccountValuationPage";
import { AdvicePage } from "@/features/advice/AdvicePage";
import { AdviceRecordPage } from "@/features/advice/AdviceRecordPage";
import { AssessmentPage } from "@/features/advice/AssessmentPage";
import { DisclosurePage } from "@/features/advice/DisclosurePage";
import { FactFindVersionPage } from "@/features/advice/FactFindVersionPage";
import { DashboardPage } from "@/features/dashboard/DashboardPage";
import { ProfilePage } from "@/features/profile/ProfilePage";
import { ReportsPage } from "@/features/reports/ReportsPage";
import { ForbiddenPage } from "@/features/session/ForbiddenPage";
import { HomePage } from "@/features/session/HomePage";
import { RequireSession } from "@/features/session/RequireSession";
import { RoleGate } from "@/features/session/RoleGate";
import { ShellLayout } from "@/layouts/ShellLayout";

export const appRoutes: RouteObject[] = [
  {
    element: <RequireSession />,
    children: [
      {
        element: <ShellLayout />,
        children: [
          { path: "/", element: <HomePage /> },
          {
            path: "/dashboard",
            element: <RoleGate><DashboardPage /></RoleGate>,
          },
          {
            path: "/accounts",
            element: <RoleGate><AccountsListPage /></RoleGate>,
          },
          {
            path: "/accounts/:id",
            element: <RoleGate><AccountDetailPage /></RoleGate>,
          },
          {
            // C53, C54: the value of one day of an own account.
            path: "/accounts/:id/valuation",
            element: <RoleGate><AccountValuationPage /></RoleGate>,
          },
          {
            path: "/advice",
            element: <RoleGate><AdvicePage /></RoleGate>,
          },
          {
            path: "/advice/risk-profile/:assessmentId",
            element: <RoleGate><AssessmentPage /></RoleGate>,
          },
          {
            path: "/advice/records/:recordId",
            element: <RoleGate><AdviceRecordPage /></RoleGate>,
          },
          {
            path: "/advice/fact-find/:number",
            element: <RoleGate><FactFindVersionPage /></RoleGate>,
          },
          {
            path: "/advice/disclosures/:disclosureId",
            element: <RoleGate><DisclosurePage /></RoleGate>,
          },
          {
            path: "/reports",
            element: <RoleGate><ReportsPage /></RoleGate>,
          },
          {
            path: "/profile",
            element: <RoleGate><ProfilePage /></RoleGate>,
          },
          { path: "/forbidden", element: <ForbiddenPage /> },
        ],
      },
    ],
  },
];

export const router = createBrowserRouter(appRoutes);

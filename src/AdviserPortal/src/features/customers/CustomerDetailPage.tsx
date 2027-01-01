import { CustomerFundTaxYear } from "@/features/fundTax/CustomerFundTaxYear";
import { InvestorRateSection } from "@/features/interest/InvestorRateSection";
import { TaxDetailsSection } from "@/features/interest/TaxDetailsSection";
import { useState } from "react";
import { Link, Outlet, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { isComplianceOfficer } from "@/features/session/roles";
import {
  ConflictNotice,
  CustodyTag,
  Muted,
  Page,
  PageHeading,
  RecordId,
  PageTabs,
  recordLinkClass,
  Section,
  StatusBadge,
} from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { CustomerBankAccountsSection } from "@/features/nominatedBankAccounts/CustomerBankAccountsSection";
import { CustomerReportsSection } from "@/features/reports/CustomerReportsSection";
import {
  useDisableCustomerMutation,
  useEnableCustomerMutation,
  useGetCustomerQuery,
} from "@/features/customers/customersApi";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";
import { personStatusTone } from "@/shared/status/personStatus";
import { accountStatusTone } from "@/features/accounts/accountStatus";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { formatAmount } from "@/shared/format/money";
import { relationshipEndedLine, relationshipEndedWord, restrictedWord } from "@/features/dueDiligence/dueDiligenceLabels";
import { TellTheFirmButton } from "@/features/monitoring/TellTheFirm";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

/**
 * adviser-portal-page-structure PS16, PS17: the page of a Customer. The header (the name, the email and the status,
 * Edit and Disable or Enable, and Created and Id under them) is on every tab; the tabs Accounts, Due diligence
 * (adviser-portal-due-diligence), Advice (adviser-portal-advice), Performance (adviser-portal-performance), Tax details,
 * Bank accounts and Reports each hold their blocks, and each reads what it shows (PS5).
 */
export function CustomerDetailPage() {
  const { id } = useParams();
  // compliance-role R23: an officer changes nothing of the Customer; adviser-portal-compliance-officer-accounts CO1: the
  // officer has the tabs Due diligence, Advice, Accounts and Bank accounts, in this order.
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  const { data, error, isLoading, refetch } = useGetCustomerQuery(id ?? "", { skip: !id });
  const [disableCustomer] = useDisableCustomerMutation();
  const [enableCustomer] = useEnableCustomerMutation();
  const [conflict, setConflict] = useState(false);

  async function runStatusChange(action: "disable" | "enable") {
    if (!data) {
      return;
    }
    if (action === "disable" && !window.confirm("Disable this customer?")) {
      return;
    }

    try {
      const body = { id: data.id, rowVersion: data.rowVersion };
      if (action === "disable") {
        await disableCustomer(body).unwrap();
      } else {
        await enableCustomer(body).unwrap();
      }
      setConflict(false);
    } catch (reason: unknown) {
      if (isStatus(reason, 409)) {
        setConflict(true);
        void refetch();
      }
    }
  }

  if (isStatus(error, 404)) {
    return <Muted>Not found</Muted>;
  }

  if (isLoading || !data) {
    return <Muted>Loading…</Muted>;
  }

  const base = `/customers/${data.id}`;
  return (
    <Page>
      <div className="flex flex-col gap-1">
        <PageHeading
          title={data.name}
          description={
            <span className="inline-flex flex-wrap items-center gap-2">
              <span>{data.email}</span>
              <StatusBadge status={data.status} tone={personStatusTone(data.status)} />
              {data.restricted ? <StatusBadge status={restrictedWord.word} tone={restrictedWord.tone} /> : null}
              {data.relationship ? <StatusBadge status={relationshipEndedWord.word} tone={relationshipEndedWord.tone} /> : null}
            </span>
          }
          actions={
            <>
              {/* adviser-portal-account-monitoring AM7: for everyone who reads the Customer, a ComplianceOfficer too. */}
              <TellTheFirmButton customerId={data.id} />
              {officer ? null : (
                <>
                  <Link to={`${base}/edit`} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
                    Edit
                  </Link>
                  {data.status === "disabled" ? (
                    <Button type="button" variant="outline" size="sm" onClick={() => void runStatusChange("enable")}>
                      Enable
                    </Button>
                  ) : (
                    <Button type="button" variant="destructive" size="sm" onClick={() => void runStatusChange("disable")}>
                      Disable
                    </Button>
                  )}
                </>
              )}
            </>
          }
        />
        {/* adviser-portal-due-diligence-file DF1: under the line of the email, on every tab. */}
        {data.relationship ? <p className="text-sm">{relationshipEndedLine(data.relationship)}</p> : null}
        <p className="text-xs text-muted-foreground">
          {`Created ${data.created.slice(0, 10)} · Id `}
          <RecordId id={data.id} />
        </p>
      </div>
      {conflict ? <ConflictNotice /> : null}
      <PageTabs
        label="Customer pages"
        tabs={
          officer
            ? [
                { to: `${base}/due-diligence`, label: "Due diligence" },
                { to: `${base}/advice`, label: "Advice" },
                { to: `${base}/accounts`, label: "Accounts" },
                { to: `${base}/bank-accounts`, label: "Bank accounts" },
              ]
            : [
                { to: base, label: "Accounts", end: true },
                { to: `${base}/due-diligence`, label: "Due diligence" },
                { to: `${base}/advice`, label: "Advice" },
                { to: `${base}/performance`, label: "Performance" },
                { to: `${base}/tax`, label: "Tax details" },
                { to: `${base}/bank-accounts`, label: "Bank accounts" },
                { to: `${base}/reports`, label: "Reports" },
              ]
        }
      />
      <Outlet />
    </Page>
  );
}

/**
 * adviser-portal-page-structure PS16, PS18: the tab Accounts of the customer page, with New account. A ComplianceOfficer
 * reads it with no New account (adviser-portal-compliance-officer-accounts CO2).
 */
export function CustomerAccountsTab() {
  const { id = "" } = useParams();
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  const [accountsPage, setAccountsPage] = useState(1);
  const currencies = useGetCurrenciesQuery();
  const accounts = useGetAccountsQuery({ page: accountsPage, customerId: id }, { skip: !id });

  if (!accounts.data) {
    return null;
  }

  return (
    <Section
      title="Accounts"
      actions={
        officer ? null : (
          <Link to={`/customers/${id}/accounts/new`} className={cn(buttonVariants({ size: "sm" }))}>
            New account
          </Link>
        )
      }
    >
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>Type</TableHead>
                <TableHead>Custody</TableHead>
                <TableHead>Currency</TableHead>
                <TableHead numeric>Cash balance</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {accounts.data.items.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>
                    <Link to={`/accounts/${item.id}`} className={recordLinkClass}>
                      {item.name}
                    </Link>
                  </TableCell>
                  <TableCell>{item.type}</TableCell>
                  <TableCell>
                    <CustodyTag custodyMode={item.custodyMode} />
                  </TableCell>
                  <TableCell>{item.currency}</TableCell>
                  <TableCell numeric>
                    {formatAmount(
                      item.cashBalance,
                      currencies.data?.find((currency) => currency.code === item.currency)?.decimalPlaces,
                    )}
                  </TableCell>
                  <TableCell>
                    <StatusBadge status={item.status} tone={accountStatusTone(item.status)} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Pager page={accountsPage} pageSize={20} totalCount={accounts.data.totalCount} onPage={setAccountsPage} />
    </Section>
  );
}

/** PS16: the tab Tax details of the customer page, with the investor rate (adviser-portal-fund-tax FT26) and the managed funds of a tax
 * year (adviser-portal-fund-tax-statements TS30). */
export function CustomerTaxTab() {
  const { id = "" } = useParams();
  return (
    <div className="flex flex-col gap-6">
      <TaxDetailsSection customerId={id} />
      <InvestorRateSection customerId={id} />
      <CustomerFundTaxYear customerId={id} />
    </div>
  );
}

/** PS16, PS18: the tab Bank accounts of the customer page, with Add bank account. */
export function CustomerBankAccountsTab() {
  const { id = "" } = useParams();
  return <CustomerBankAccountsSection customerId={id} />;
}

/** PS16: the tab Reports of the customer page. */
export function CustomerReportsTab() {
  const { id = "" } = useParams();
  return <CustomerReportsSection customerId={id} />;
}

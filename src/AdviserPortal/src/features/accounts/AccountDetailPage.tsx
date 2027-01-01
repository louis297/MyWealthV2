import { useGetCustomerQuery } from "@/features/customers/customersApi";
import { custodialGate, CustodialGateSentence, relationshipEnded, RelationshipEndedSentence } from "@/features/dueDiligence/CustodialGate";
import { useState } from "react";
import { useAppSelector } from "@/app/hooks";
import { AssignmentReasons } from "@/features/adviceReview/AdviceReviewLines";
import { canAccessAccounts, isComplianceOfficer, roles } from "@/features/session/roles";
import { complianceOfficerAccountTabs } from "@/features/session/complianceOfficerPages";
import { FundTaxOfAccount } from "@/features/accounts/FundTaxOfAccount";
import { AccountInProgressSection } from "@/features/accounts/AccountInProgressSection";
import { AccountValueSection } from "@/features/accounts/AccountValueSection";
import { DividendReinvestmentSection } from "@/features/accounts/DividendReinvestmentSection";
import { Link, Navigate, Outlet, useNavigate, useOutletContext, useParams } from "react-router";
import { AssignmentRebalanceLine } from "@/features/rebalances/AssignmentRebalanceLine";
import { noChangeSentence } from "@/features/rebalances/rebalanceLabels";
import { ConflictNotice, CustodyTag, DetailGrid, DetailItem, FieldRow, Messages, Muted, Page, PageHeading, PageTabs, RecordId, recordLinkClass, Section, SelectField, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type Account,
  type CustomerAccount,
  type FundAccount,
  useCloseAccountMutation,
  useGetAccountHoldingsQuery,
  useGetAccountQuery,
  useGetDepositInstructionsQuery,
  useReopenAccountMutation,
} from "@/features/accounts/accountsApi";
import { isCustodial } from "@/features/accounts/custodyRules";
import { FundLink } from "@/features/managedFunds/fundOfRecord";
import { formatUnits } from "@/features/managedFunds/units";
import { useGetDealingFundsQuery } from "@/features/unitDealing/unitDealingApi";
import { useGetManagedFundQuery } from "@/features/managedFunds/managedFundsApi";
import { withdrawalStatusLabel } from "@/features/withdrawals/withdrawalLabels";
import { useGetWithdrawalQuery } from "@/features/withdrawals/withdrawalsApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import {
  type RebalanceProposal,
  useAssignPortfolioMutation,
  useGetAccountPortfolioQuery,
  useGetPortfolioQuery,
  useGetPortfoliosQuery,
  useRebalanceAccountMutation,
  useUnassignPortfolioMutation,
} from "@/features/portfolios/portfoliosApi";
import {
  AdviceLinkLines,
  AssignAdviceFields,
  Assignments,
  EarlierAssignments,
  LinkAdviceButton,
  NeedsAdviceSentence,
  useAssignAdvice,
} from "@/features/portfolios/AssignmentAdvice";
import { shortDay } from "@/features/orders/orderLabels";
import { rateLine } from "@/features/transactions/fxFormat";
import { canReverse, ListReverseAction, transactionTypeLabel } from "@/features/transactions/ReverseTransactionButton";
import { typeWords } from "@/features/transactions/transactionTypes";
import { type TransactionCash, useGetTransactionsQuery } from "@/features/transactions/transactionsApi";
import { formatAmount, formatMoney, sumAmounts } from "@/shared/format/money";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";
import { BookedAtCell } from "@/features/transactions/BookedAtCell";
import { accruedInterestNote } from "@/features/interest/interestText";
import { availableBelowZeroLine } from "@/features/advisoryFees/advisoryFeeText";
import { useGetAccountClosureQuery } from "@/features/advisoryFees/advisoryFeesApi";
import { cn } from "cn";
import { accountStatusTone } from "@/features/accounts/accountStatus";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

function problemMessages(error: unknown): string[] {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return [];
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string } }).data;
  if (data?.errors) {
    return Object.values(data.errors).flat();
  }
  if (data?.detail) {
    return [data.detail];
  }
  return [];
}


/**
 * trade-fees R22: the activity row shows the sum of this account's cash legs, and the `Fee` legs in it
 * on a second line (adviser-portal-fees F13).
 */
function ActivityAmount({
  legs,
  decimalPlaces,
  feeLine = true,
}: {
  legs: TransactionCash[];
  decimalPlaces: number | undefined;
  /** FA26: an advisory fee collection is the fee, so it has no "incl. fee" line. */
  feeLine?: boolean;
}) {
  if (legs.length === 0) {
    return null;
  }
  const currency = legs[0].currency;
  const fees = legs.filter((leg) => leg.role === "Fee");
  const taxes = legs.filter((leg) => leg.role === "Tax");
  return (
    <>
      {formatMoney(sumAmounts(legs.map((leg) => leg.amount)), currency, decimalPlaces)}
      {feeLine && fees.length > 0 ? (
        <p className="text-muted-foreground text-xs">
          {`incl. fee ${formatMoney(Math.abs(sumAmounts(fees.map((leg) => leg.amount))), currency, decimalPlaces)}`}
        </p>
      ) : null}
      {taxes.length > 0 ? (
        // interest-run D61: the tax withheld from an interest posting, as a fee is shown.
        <p className="text-muted-foreground text-xs">
          {`incl. tax ${formatMoney(Math.abs(sumAmounts(taxes.map((leg) => leg.amount))), currency, decimalPlaces)}`}
        </p>
      ) : null}
    </>
  );
}

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

function canPostSecurity(type: string, status: string) {
  return status === "Open" && (type === "Brokerage" || type === "Other");
}

/** What the header of the account page gives its tabs: the account, its decimal places and whether it is closing. */
export type AccountPageContext = { account: Account; places: number | undefined; closing: boolean };

/** The account of the page, for a tab of the account page (adviser-portal-page-structure PS3). */
export function useAccountPage() {
  return useOutletContext<AccountPageContext>();
}

/**
 * adviser-portal-page-structure PS9, PS10: the page of an account. The header (the name, a line with the Customer as a
 * link, the type, the custody tag, the currency and the status, and Close or Reopen) and the notice of a closure are
 * on every tab; the tabs are Overview, Holdings, Activity and Valuation, and for a Custodial account Advisory fee and
 * Settings. adviser-portal-managed-funds FU33 to FU35: an account of a managed fund names the fund in the place of the
 * Customer, has no tab Advisory fee, and is closed with the plain close.
 */
export function AccountDetailPage() {
  const { id } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  // adviser-portal-compliance-officer-accounts CO4: a ComplianceOfficer reads the account with no action and no notice
  // of a closure, whose read takes account-closures.read (CR1, CR2).
  const officer = isComplianceOfficer(role);
  const account = useGetAccountQuery(id ?? "", { skip: !id });
  // D55 (account-closure R11): an Account with a closure in progress is closing.
  const closing = account.data?.closure?.status === "InProgress";
  const closureWithdrawal = useGetWithdrawalQuery(account.data?.closure?.withdrawalId ?? "", {
    skip: officer || !closing || !account.data?.closure?.withdrawalId,
  });
  // adviser-portal-advisory-fees FA33: the fee a closure took and waived, from the closure item.
  const closureForFee = account.data?.closure;
  const closureFee = useGetAccountClosureQuery(
    { accountId: id ?? "", closureId: closureForFee?.id ?? "" },
    {
      skip:
        officer ||
        !closureForFee ||
        !(closureForFee.status === "InProgress" || (account.data?.status === "Closed" && closureForFee.status === "Completed")),
    },
  );
  const [closeAccount] = useCloseAccountMutation();
  const [reopenAccount] = useReopenAccountMutation();
  // adviser-portal-due-diligence DD25: the gate of a Closed Custodial account. adviser-portal-due-diligence-file DF5:
  // an end of the relationship refuses a reopen of both custody modes, so the Customer item is read for every Closed account.
  const closed = account.data?.status === "Closed";
  const closedCustodial = closed && account.data?.custodyMode === "Custodial";
  const customer = useGetCustomerQuery(account.data?.customerId ?? "", { skip: officer || !closed || !account.data?.customerId });
  const ended = closed && relationshipEnded(customer.data);
  const gate = closedCustodial && account.data?.customerId ? custodialGate(customer.data) : null;
  const isTenantAdmin = role === roles.tenantAdmin;
  const currencies = useGetCurrenciesQuery();
  const [messages, setMessages] = useState<string[]>([]);
  const [conflict, setConflict] = useState(false);

  async function onLifecycle(action: "close" | "reopen") {
    const current = account.data;
    if (!current) {
      return;
    }
    const closing = action === "close";
    if (current.status !== (closing ? "Open" : "Closed")) {
      return;
    }
    if (!window.confirm(closing ? "Close this account?" : "Reopen this account?")) {
      return;
    }
    try {
      const body = { id: current.id, rowVersion: current.rowVersion };
      if (closing) {
        await closeAccount(body).unwrap();
      } else {
        await reopenAccount(body).unwrap();
      }
      setMessages([]);
      setConflict(false);
    } catch (error: unknown) {
      if (isStatus(error, 409)) {
        setConflict(true);
        setMessages([]);
        void account.refetch();
        return;
      }
      setConflict(false);
      setMessages(problemMessages(error));
    }
  }

  if (isNotFound(account.error)) {
    return <Muted>Not found</Muted>;
  }

  if (!account.data) {
    return <Muted>Loading…</Muted>;
  }

  const data = account.data;
  const places = currencies.data?.find((currency) => currency.code === data.currency)?.decimalPlaces;
  const closedByClosure = !officer && data.status === "Closed" && data.closure?.status === "Completed" && data.closure.completedAt
    ? formatInstant(data.closure.completedAt).slice(0, 10)
    : null;
  const base = `/accounts/${data.id}`;
  const context: AccountPageContext = { account: data, places, closing };

  return (
    <Page>
      {/* PS10: the header, then the account's own id (names-not-ids Decision 1). */}
      <div className="flex flex-col gap-1">
        <PageHeading
          title={data.name}
          description={
            <span className="inline-flex flex-wrap items-center gap-x-2 gap-y-1">
              {data.customerId === null ? (
                <span>
                  {"Fund account of "}
                  <FundLink record={data} />
                </span>
              ) : (
                <Link to={`/customers/${data.customerId}`} className={recordLinkClass}>
                  {data.customerName || "Customer"}
                </Link>
              )}
              <span>{data.type}</span>
              <CustodyTag custodyMode={data.custodyMode} />
              <span>{data.currency}</span>
              <StatusBadge status={data.status} tone={accountStatusTone(data.status)} />
            </span>
          }
          actions={
            officer || closing ? null : data.status === "Open" && isCustodial(data) && data.customerId !== null ? (
              // D53: a Custodial account is closed with an account closure.
              <Link to={`${base}/close`} className={cn(buttonVariants({ variant: "destructive" }))}>
                Close
              </Link>
            ) : data.status === "Open" ? (
              <Button type="button" variant="destructive" onClick={() => void onLifecycle("close")}>
                Close
              </Button>
            ) : ended && data.customerId !== null ? (
              <RelationshipEndedSentence customerId={data.customerId} withLink={isTenantAdmin} />
            ) : gate && data.customerId !== null ? (
              <CustodialGateSentence gate={gate} customerId={data.customerId} />
            ) : (
              <Button type="button" variant="outline" onClick={() => void onLifecycle("reopen")}>
                Reopen
              </Button>
            )
          }
        />
        <p className="text-xs text-muted-foreground">
          {"Id "}
          <RecordId id={data.id} />
        </p>
      </div>
      {!officer && closing && data.closure ? (
        <Card>
          <CardContent className="flex flex-col gap-2">
            <p>
              {`Being closed. ${formatMoney(data.closure.payoutAmount, data.currency, places)} is being paid out (${
                closureWithdrawal.data ? withdrawalStatusLabel(closureWithdrawal.data.status) : "…"
              }). The account accepts no new activity.`}
            </p>
            {(closureFee.data?.advisoryFeeCollected ?? 0) > 0 ? (
              <p>{`An advisory fee of ${formatMoney(closureFee.data?.advisoryFeeCollected ?? 0, data.currency, places)} was taken first.`}</p>
            ) : null}
            {data.closure.withdrawalId ? (
              <Link to={`/withdrawals/${data.closure.withdrawalId}`} className={recordLinkClass}>
                View the withdrawal
              </Link>
            ) : null}
          </CardContent>
        </Card>
      ) : null}
      {closedByClosure ? (
        <div className="text-muted-foreground text-sm">
          <p>{`Closed by account closure on ${closedByClosure}`}</p>
          {(closureFee.data?.advisoryFeeCollected ?? 0) > 0 ? (
            <p>{`Advisory fee taken at the closure: ${formatMoney(closureFee.data?.advisoryFeeCollected ?? 0, data.currency, places)}.`}</p>
          ) : null}
          {(closureFee.data?.advisoryFeeWaived ?? 0) > 0 ? (
            <p>{`Advisory fee waived at the closure: ${formatMoney(closureFee.data?.advisoryFeeWaived ?? 0, data.currency, places)}.`}</p>
          ) : null}
        </div>
      ) : null}
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={messages} />
      <PageTabs
        label="Account pages"
        tabs={[
          { to: base, label: "Overview", end: true },
          // adviser-portal-fund-tax FT31: the tax lines of the account are a page under Holdings.
          { to: `${base}/holdings`, label: "Holdings", also: [`${base}/fund-tax`] },
          { to: `${base}/activity`, label: "Activity" },
          { to: `${base}/valuation`, label: "Valuation" },
          ...(isCustodial(data)
            ? [
                ...(data.customerId === null ? [] : [{ to: `${base}/advisory-fee`, label: "Advisory fee" }]),
                { to: `${base}/settings`, label: "Settings" },
              ]
            : []),
        ].filter((tab) => !officer || complianceOfficerAccountTabs.some((path) => tab.to === (path ? `${base}/${path}` : base)))}
      />
      <Outlet context={context} />
    </Page>
  );
}

/** adviser-portal-page-structure PS11: the tab Overview of the account page. The money of a fund account leaves by no
 * action of a person, and its value is no return of the fund (adviser-portal-managed-funds FU34, FU35). */
export function AccountOverviewTab() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { account: data, places, closing } = useAccountPage();
  const officer = isComplianceOfficer(role);
  // D55: a closing account accepts no new activity, so every action is hidden; a ComplianceOfficer has none (CR2).
  const open = data.status === "Open" && !closing && !officer;
  const custodial = isCustodial(data);
  const ofFund = data.customerId === null;
  const link = cn(buttonVariants({ variant: "outline", size: "sm" }));

  return (
    <div className="flex flex-col gap-4">
      {open ? (
        // adviser-portal-page-structure "Actions": the actions on the cash of the account, at the right of the tab.
        <div className="flex flex-wrap justify-end gap-2">
          {ofFund ? null : (
            <Link to={`/accounts/${data.id}/transfer`} className={link}>
              Transfer
            </Link>
          )}
          <Link to={`/accounts/${data.id}/convert`} className={link}>
            Convert
          </Link>
          {ofFund ? null : custodial ? (
            // D44 (withdrawals R45): cash leaves a Custodial account as a withdrawal.
            <Link to={`/accounts/${data.id}/withdraw`} className={link}>
              Withdraw
            </Link>
          ) : (
            // D18: an External account enters its cash by hand, from the form of a new Transaction.
            <Link to={`/accounts/${data.id}/transactions/new?type=TransferIn`} className={link}>
              Cash in or out
            </Link>
          )}
          {custodial && role === roles.tenantAdmin ? (
            <Link to={`/accounts/${data.id}/adjust`} className={link}>
              Adjust
            </Link>
          ) : null}
        </div>
      ) : null}
      <Card>
        <CardContent>
          {/* PS10, PS11: the type, the custody, the currency and the status are in the header. */}
          <DetailGrid>
            <DetailItem label={isCustodial(data) ? "Cash" : "Cash balance"}>{formatMoney(data.cashBalance, data.currency, places)}</DetailItem>
            {isCustodial(data) && (data.reservedCash ?? 0) !== 0 ? (
              // D69: withdrawals and orders; adviser-portal-fund-dealing UD19: applications that wait.
              <DetailItem label="Reserved">
                {formatMoney(data.reservedCash ?? 0, data.currency, places)}
                {ofFund ? null : (
                  <span className="text-muted-foreground mt-1 block text-xs">For open withdrawals, orders and applications.</span>
                )}
              </DetailItem>
            ) : null}
            {isCustodial(data) && !ofFund && (data.unpaidAdvisoryFee ?? 0) > 0 ? (
              // adviser-portal-advisory-fees FA18: the unpaid advisory fee is taken off available cash.
              <DetailItem label="Advisory fee unpaid">{formatMoney(data.unpaidAdvisoryFee ?? 0, data.currency, places)}</DetailItem>
            ) : null}
            {isCustodial(data) ? (
              <DetailItem label="Available">
                {formatMoney(data.availableCash ?? data.cashBalance, data.currency, places)}
                {(data.availableCash ?? 0) < 0 ? (
                  <span className="text-muted-foreground mt-1 block text-xs">{availableBelowZeroLine}</span>
                ) : null}
              </DetailItem>
            ) : null}
            {isCustodial(data) && (data.unsettledCash ?? 0) !== 0 ? (
              <DetailItem label="Not settled">{formatMoney(data.unsettledCash ?? 0, data.currency, places)}</DetailItem>
            ) : null}
            {isCustodial(data) ? (
              <DetailItem label="Available to withdraw">
                {formatMoney(data.withdrawableCash ?? data.availableCash ?? data.cashBalance, data.currency, places)}
              </DetailItem>
            ) : null}
            {isCustodial(data) && data.depositReference ? (
              <DetailItem label="Deposit reference">{data.depositReference}</DetailItem>
            ) : null}
            {isCustodial(data) && !ofFund && (data.accruedInterest ?? 0) > 0 ? (
              // interest-run D62: interest accrued and not yet paid, to 4 decimals.
              <DetailItem label="Interest accrued, not yet paid">
                {`${(data.accruedInterest ?? 0).toFixed(4)} ${data.currency}${data.interestAccruedThrough ? ` up to ${data.interestAccruedThrough}` : ""}`}
                <span className="text-muted-foreground mt-1 block text-xs">{accruedInterestNote}</span>
              </DetailItem>
            ) : null}
          </DetailGrid>
        </CardContent>
      </Card>
      {!ofFund && (isCustodial(data) || data.valuedThrough) ? <AccountValueSection account={data} decimalPlaces={places} /> : null}
      {isCustodial(data) ? (
        <AccountInProgressSection
          accountId={data.id}
          withOrders={!officer}
          withMoves={!ofFund}
          withAdjustments={role === roles.tenantAdmin}
        />
      ) : null}
    </div>
  );
}

/**
 * adviser-portal-page-structure PS12: the tab Holdings of the account page. A ComplianceOfficer has no tab Settings, and
 * reads the assignments of a Custodial account under the holdings (adviser-portal-advice-records AR26).
 * adviser-portal-fund-tax FT30: what managed funds worked out for a Custodial account of a Customer.
 */
export function AccountHoldingsTab() {
  const { account } = useAccountPage();
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  return (
    <div className="flex flex-col gap-4">
      <HoldingsSection />
      {isCustodial(account) && account.customerId !== null ? <FundTaxOfAccount accountId={account.id} /> : null}
      {officer && isCustodial(account) && account.customerId !== null ? (
        <Section title="Portfolio and advice">
          <Assignments customerId={account.customerId} accountId={account.id} portfolioLinks={false} />
          <AssignmentReasons customerId={account.customerId} accountId={account.id} />
        </Section>
      ) : null}
    </div>
  );
}

/**
 * The table of holdings, with the Target column when the account follows a portfolio, and a line that names the portfolio
 * with a link to the Settings tab.
 */
function HoldingsSection() {
  const { account: data, closing } = useAccountPage();
  // adviser-portal-compliance-officer-accounts CO4: a ComplianceOfficer reads no portfolio, so it has no Target column
  // and no line about a portfolio (CR1), and no action (CR2).
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  // P13: only an Open Custodial account can hold a portfolio (custody-modes R14).
  const eligible = data.status === "Open" && isCustodial(data) && data.customerId !== null && !officer;
  const holdings = useGetAccountHoldingsQuery(data.id);
  const assignment = useGetAccountPortfolioQuery(data.id, { skip: !eligible });
  const targetPortfolio = useGetPortfolioQuery(assignment.data?.portfolioId ?? "", {
    skip: assignment.data?.status !== "Active",
  });
  const currencies = useGetCurrenciesQuery();
  // D55: a closing account accepts no new activity, so every action is hidden.
  const open = data.status === "Open" && !closing && !officer;
  // adviser-portal-fund-dealing UD1, UD3: units are applied for and redeemed on a Custodial account of a Customer.
  const ofCustomer = isCustodial(data) && data.customerId !== null;
  const deals = open && ofCustomer;
  // adviser-portal-fund-update UP36: every reader of such an account, also of a Closed one, reads which funds have a fund update.
  const dealingFunds = useGetDealingFundsQuery(undefined, { skip: !ofCustomer });

  if (!holdings.data) {
    return <Muted>Loading…</Muted>;
  }

  const items = holdings.data.items;
  const locked = assignment.isSuccess && assignment.data?.status === "Active";
  const funds = deals ? (dealingFunds.data?.items ?? []) : [];
  const fundOfUnits = new Map(funds.map((fund) => [fund.instrumentId, fund]));
  const updatesOf = (instrumentId: string) =>
    dealingFunds.data?.items.find((fund) => fund.instrumentId === instrumentId && fund.latestFundUpdate !== null)?.managedFundId;
  const unitsReserved = (fundId: string) => data.reservedUnits?.find((entry) => entry.managedFundId === fundId)?.units ?? 0;
  const link = cn(buttonVariants({ variant: "outline", size: "sm" }));
  const actions = !open ? null : isCustodial(data) ? (
    <div className="flex flex-wrap items-center justify-end gap-2">
      {data.type === "Brokerage" || data.type === "Other" ? (
        // D69: a trade on a Custodial account is an order; an assigned account follows its portfolio.
        locked ? (
          <span className="flex items-center gap-2">
            <Button type="button" variant="outline" size="sm" disabled>
              Place order
            </Button>
            <span className="text-muted-foreground text-sm">This account follows a portfolio.</span>
          </span>
        ) : (
          <Link to={`/accounts/${data.id}/order`} className={link}>
            Place order
          </Link>
        )
      ) : null}
      {funds.some((fund) => fund.baseCurrency === data.currency) ? (
        // adviser-portal-fund-dealing UD1, UD2.
        locked ? (
          <span className="flex items-center gap-2">
            <Button type="button" variant="outline" size="sm" disabled>
              Apply for units
            </Button>
            <span className="text-muted-foreground text-sm">An account that follows a portfolio cannot apply for units.</span>
          </span>
        ) : (
          <Link to={`/accounts/${data.id}/apply`} className={link}>
            Apply for units
          </Link>
        )
      ) : null}
      {/* in-kind-transfers D86: securities move in or out by an in-kind transfer. FU35: not of a fund account. */}
      {data.customerId === null ? null : locked ? (
        <span className="flex items-center gap-2">
          <Button type="button" variant="outline" size="sm" disabled>
            Transfer securities
          </Button>
          <span className="text-muted-foreground text-sm">This account follows a portfolio.</span>
        </span>
      ) : (
        <Link to={`/accounts/${data.id}/transfer-securities`} className={link}>
          Transfer securities
        </Link>
      )}
    </div>
  ) : canPostSecurity(data.type, data.status) ? (
    // D18: an External account enters its securities by hand; the form groups its types (PS32).
    <Link to={`/accounts/${data.id}/transactions/new?type=Buy`} className={link}>
      New transaction
    </Link>
  ) : null;
  const weights = new Map((targetPortfolio.data?.lines ?? []).map((line) => [line.instrumentId, line.targetWeight]));
  const held = new Set(items.map((item) => item.instrumentId));
  const placesOf = (code: string) => currencies.data?.find((currency) => currency.code === code)?.decimalPlaces;
  const holdingRows = [
    ...items.map((item) => ({
      key: item.id,
      fund: fundOfUnits.get(item.instrumentId),
      updates: updatesOf(item.instrumentId),
      symbol: item.symbol,
      name: item.name,
      quantity: String(item.quantity),
      reserved: item.reservedQuantity ?? 0,
      unsettled: item.unsettledQuantity ?? 0,
      cost: formatAmount(item.cost, placesOf(item.costCurrency)),
      costCurrency: item.costCurrency,
      target: weights.has(item.instrumentId) ? String(weights.get(item.instrumentId)) : "—",
    })),
    ...(targetPortfolio.data?.lines ?? [])
      .filter((line) => !held.has(line.instrumentId))
      // names-not-ids S2: a line names its instrument, a disabled one too.
      .map((line) => ({
        key: line.instrumentId,
        fund: undefined,
        updates: undefined,
        symbol: line.symbol,
        name: line.name,
        quantity: "—",
        reserved: 0,
        unsettled: 0,
        cost: "—",
        costCurrency: "—",
        target: String(line.targetWeight),
      })),
  ];

  return (
    <Section title="Holdings" actions={actions}>
      {locked && targetPortfolio.data ? (
        <p className="text-sm">
          <span>{`This account follows the portfolio ${targetPortfolio.data.name}.`}</span>{" "}
          <Link to={`/accounts/${data.id}/settings`} className={recordLinkClass}>
            Portfolio settings
          </Link>
        </p>
      ) : null}
      {items.length === 0 ? (
        <Muted>No holdings.</Muted>
      ) : (
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Holdings" className={locked ? "max-sm:[&_[data-slot=table-cell]]:block max-sm:[&_[data-slot=table-head]]:block" : undefined}>
            <TableHeader>
              <TableRow>
                <TableHead>Symbol</TableHead>
                <TableHead>Name</TableHead>
                <TableHead numeric>Quantity</TableHead>
                <TableHead numeric>Cost</TableHead>
                <TableHead>Cost currency</TableHead>
                {locked ? <TableHead numeric>Target</TableHead> : null}
              </TableRow>
            </TableHeader>
            <TableBody>
              {(locked ? holdingRows : items.map((item) => ({
                key: item.id,
                fund: fundOfUnits.get(item.instrumentId),
                updates: updatesOf(item.instrumentId),
                symbol: item.symbol,
                name: item.name,
                quantity: String(item.quantity),
                reserved: item.reservedQuantity ?? 0,
                unsettled: item.unsettledQuantity ?? 0,
                cost: formatAmount(item.cost, placesOf(item.costCurrency)),
                costCurrency: item.costCurrency,
                target: "",
              }))).map((item) => (
                <TableRow key={item.key}>
                  <TableCell>{item.symbol}</TableCell>
                  <TableCell>
                    {item.name}
                    {item.updates ? (
                      <Link to={`/fund-updates/${item.updates}`} className={`${recordLinkClass} block text-xs`}>Fund updates</Link>
                    ) : null}
                  </TableCell>
                  <TableCell numeric>
                    {item.quantity}
                    {/* D69: the part live sell orders reserve. */}
                    {item.reserved > 0 ? <p className="text-muted-foreground text-xs">{`${item.reserved} reserved`}</p> : null}
                    {/* in-kind-transfers D86: bought and not settled yet. */}
                    {item.unsettled > 0 ? <p className="text-muted-foreground text-xs">{`${item.unsettled} not settled`}</p> : null}
                    {item.fund && unitsReserved(item.fund.managedFundId) > 0 ? (
                      <p className="text-muted-foreground text-xs">
                        {`${formatUnits(unitsReserved(item.fund.managedFundId))} units reserved for a redemption`}
                      </p>
                    ) : null}
                    {item.fund ? (
                      <Link to={`/accounts/${data.id}/redeem?fund=${item.fund.managedFundId}`} className={`${recordLinkClass} text-xs`}>
                        Redeem
                      </Link>
                    ) : null}
                  </TableCell>
                  <TableCell numeric>{item.cost}</TableCell>
                  <TableCell>{item.costCurrency}</TableCell>
                  {locked ? <TableCell numeric>{item.target}</TableCell> : null}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      )}
      {items.some((item) => fundOfUnits.has(item.instrumentId)) ? (
        <Muted>Units of a managed fund are issued and cancelled by the fund. They cannot be bought, sold or transferred.</Muted>
      ) : null}
    </Section>
  );
}

/**
 * adviser-portal-page-structure PS13: the tab Activity of the account page: every Transaction of the account, 20 to a
 * page, with Reverse as before.
 */
export function AccountActivityTab() {
  const { account: data, places, closing } = useAccountPage();
  // adviser-portal-compliance-officer-accounts CO4: a ComplianceOfficer has no New transaction and no Reverse (CR2).
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  const [page, setPage] = useState(1);
  const transactions = useGetTransactionsQuery({ accountId: data.id, page });

  // D18: an External account enters a Transaction by hand; the form groups its types (PS32).
  const actions =
    !officer && !isCustodial(data) && data.status === "Open" && !closing ? (
      <Link
        to={`/accounts/${data.id}/transactions/new?type=Buy`}
        className={cn(buttonVariants({ variant: "outline", size: "sm" }))}
      >
        New transaction
      </Link>
    ) : null;

  return (
    <Section title="Activity" actions={actions}>
      {transactions.data && transactions.data.items.length === 0 ? <Muted>No activity.</Muted> : null}
      {(transactions.data?.items.length ?? 0) === 0 ? null : (
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Activity">
            <TableHeader>
              <TableRow>
                <TableHead>Type</TableHead>
                <TableHead>Booked at</TableHead>
                <TableHead numeric>Amount</TableHead>
                <TableHead>
                  <span className="sr-only">Actions</span>
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {transactions.data?.items.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>
                    {/* names-not-ids Decision 6: a Transaction is linked by its type. */}
                    <Link to={`/transactions/${item.id}`} className={recordLinkClass}>
                      {item.corporateAction || item.advisoryFee || item.fundTax ? transactionTypeLabel(item) : typeWords(item.type)}
                    </Link>
                  </TableCell>
                  <TableCell>
                    <BookedAtCell item={item} />
                  </TableCell>
                  <TableCell numeric>
                    <ActivityAmount
                      legs={item.cash.filter((leg) => leg.accountId === data.id)}
                      decimalPlaces={places}
                      feeLine={!item.advisoryFee}
                    />
                    {item.fx ? <p className="text-muted-foreground text-xs">{rateLine(item.fx)}</p> : null}
                    {/* D74: a fill that has not settled. */}
                    {item.execution && !item.execution.settledAt ? (
                      <p className="text-muted-foreground text-xs">{`Settles ${shortDay(item.execution.settlementDate)}`}</p>
                    ) : null}
                  </TableCell>
                  <TableCell>{!officer && canReverse(item) && !closing ? <ListReverseAction item={item} /> : null}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      )}
      {transactions.data ? (
        <Pager page={page} pageSize={20} totalCount={transactions.data.totalCount} onPage={setPage} />
      ) : null}
    </Section>
  );
}

/**
 * adviser-portal-page-structure PS15: the tab Settings of the account page: Portfolio (assign, unassign, rebalance),
 * Dividends and Deposit instructions. An External account has no such tab, so its address opens the first tab (PS6).
 * An account of a managed fund has Deposit instructions only (adviser-portal-managed-funds FU34).
 */
export function AccountSettingsTab() {
  const { account } = useAccountPage();
  return account.customerId === null ? <FundAccountSettings account={account} /> : <CustomerAccountSettings account={account} />;
}

function FundAccountSettings({ account }: { account: FundAccount }) {
  const fund = useGetManagedFundQuery(account.managedFundId);
  if (!fund.data && !fund.isError) {
    return <Muted>Loading…</Muted>;
  }
  return fund.data?.unit ? (
    <Section title="Deposit instructions">
      <Muted>{fundWithUnitsSentence}</Muted>
    </Section>
  ) : account.status === "Open" ? (
    <DepositInstructionsSection account={account} />
  ) : null;
}

/** FU34: fund-dealing R36, a fund with a unit takes no deposit. */
const fundWithUnitsSentence =
  "Money comes into a fund with units by an application. A deposit with this account's reference is not matched.";

function CustomerAccountSettings({ account: data }: { account: CustomerAccount }) {
  const { id } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { closing } = useAccountPage();
  // P13: only an Open Custodial account can hold a portfolio (custody-modes R14).
  const eligible = data.status === "Open" && isCustodial(data);
  const assignment = useGetAccountPortfolioQuery(id ?? "", { skip: !id || !eligible });
  const portfolioChoices = useGetPortfoliosQuery({ pageSize: 100 }, { skip: !eligible });
  const [assignPortfolio] = useAssignPortfolioMutation();
  const [unassignPortfolio] = useUnassignPortfolioMutation();
  const [rebalanceAccount] = useRebalanceAccountMutation();
  const [portfolioId, setPortfolioId] = useState("");
  const advice = useAssignAdvice(data.customerId, data.id);
  const [assignStatus, setAssignStatus] = useState<string | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const [conflict, setConflict] = useState(false);
  const navigate = useNavigate();

  /** P14: a proposal opens its page; nothing to trade says so; a refusal shows the server message. */
  function onProposal(result: RebalanceProposal) {
    setMessages([]);
    if (result.status === "Proposed") {
      setAssignStatus(null);
      void navigate(`/rebalances/${result.rebalanceId}`);
      return;
    }
    setAssignStatus(noChangeSentence);
  }

  async function onRebalance() {
    if (!id) {
      return;
    }
    try {
      onProposal(await rebalanceAccount(id).unwrap());
    } catch (error: unknown) {
      const problems = problemMessages(error);
      setAssignStatus(null);
      setMessages(problems.length > 0 ? problems : ["Rebalance failed. Check the message and try again."]);
    }
  }

  async function onUnassign() {
    if (!id) {
      return;
    }
    try {
      await unassignPortfolio(id).unwrap();
      setAssignStatus(null);
      setPortfolioId("");
      setMessages([]);
    } catch (error: unknown) {
      setMessages(problemMessages(error));
    }
  }

  async function onAssign() {
    if (!id || !portfolioId) {
      return;
    }
    try {
      const result = await assignPortfolio({ accountId: id, portfolioId, ...advice.body }).unwrap();
      setConflict(false);
      advice.clear();
      onProposal(result);
    } catch (error: unknown) {
      advice.onRefused(error);
      setAssignStatus(null);
      setConflict(false);
      setMessages(problemMessages(error));
    }
  }

  const locked = assignment.isSuccess && assignment.data?.status === "Active";
  const followed = portfolioChoices.data?.items.find((item) => item.id === assignment.data?.portfolioId);

  if (!isCustodial(data)) {
    return <Navigate to={`/accounts/${data.id}`} replace />;
  }

  return (
    <div className="flex flex-col gap-4">
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={messages} />
      {eligible && !closing && (portfolioChoices.data || portfolioChoices.isError) ? (
        <Section title="Portfolio">
          {locked ? (
            <div className="flex flex-wrap items-end gap-3">
              <Button type="button" variant="outline" onClick={() => void onUnassign()}>
                Unassign
              </Button>
              <Button type="button" variant="outline" onClick={() => void onRebalance()}>
                Rebalance
              </Button>
              <LinkAdviceButton customerId={data.customerId} accountId={data.id} />
            </div>
          ) : (
            <div className="flex flex-col gap-3">
              <NeedsAdviceSentence months={advice.months} />
              <FieldRow>
                <SelectField
                  id="account-portfolio"
                  width="long"
                  label="Portfolio"
                  value={portfolioId}
                  onChange={(event) => setPortfolioId(event.target.value)}
                >
                  <SelectItem value="">Select a portfolio</SelectItem>
                  {(portfolioChoices.data?.items ?? [])
                    .filter((item) => item.isActive)
                    .map((item) => (
                      <SelectItem key={item.id} value={item.id}>
                        {item.name}
                      </SelectItem>
                    ))}
                </SelectField>
                <Button type="button" onClick={() => void onAssign()} disabled={!portfolioId || !advice.ready}>
                  Assign
                </Button>
              </FieldRow>
              <AssignAdviceFields advice={advice} portfolioId={portfolioId} />
            </div>
          )}
          {locked && followed ? (
            <p className="text-sm">
              {"This account follows the portfolio "}
              <Link to={`/portfolios/${followed.id}`} className={recordLinkClass}>
                {followed.name}
              </Link>
              .
            </p>
          ) : null}
          {locked ? <AssignmentRebalanceLine rebalance={assignment.data?.rebalance ?? null} /> : null}
          {locked && assignment.data?.advice ? (
            <AdviceLinkLines customerId={data.customerId} advice={assignment.data.advice} />
          ) : null}
          {locked ? <AssignmentReasons customerId={data.customerId} accountId={data.id} /> : null}
          {assignStatus ? <p>{assignStatus}</p> : null}
          <EarlierAssignments customerId={data.customerId} accountId={data.id} />
        </Section>
      ) : null}
      {isCustodial(data) ? (
        <DividendReinvestmentSection
          account={data}
          canManage={canAccessAccounts(role)}
          followsPortfolio={assignment.data?.status === "Active"}
        />
      ) : null}
      {eligible ? <DepositInstructionsSection account={data} /> : null}
    </div>
  );
}

/** client-money-accounts R22: where to pay in to an Open Custodial account. */
function DepositInstructionsSection({ account }: { account: Account }) {
  const depositInstructions = useGetDepositInstructionsQuery(account.id);
  return (
    <Section title="Deposit instructions">
      {depositInstructions.data ? (
        <Card>
          <CardContent>
            <DetailGrid>
              <DetailItem label="Bank">{depositInstructions.data.bankName}</DetailItem>
              <DetailItem label="Account name">{depositInstructions.data.accountName}</DetailItem>
              <DetailItem label="Account number">{depositInstructions.data.accountNumber}</DetailItem>
              <DetailItem label="Reference">{depositInstructions.data.reference}</DetailItem>
              <DetailItem label="Currency">{depositInstructions.data.currency}</DetailItem>
            </DetailGrid>
            <p className="text-muted-foreground mt-3 text-sm">
              Deposits are credited from the bank statement when the customer pays in with this reference.
            </p>
          </CardContent>
        </Card>
      ) : isNotFound(depositInstructions.error) ? (
        <Muted>{`No client money account in ${account.currency}. Ask the platform operator to add one.`}</Muted>
      ) : depositInstructions.isError ? (
        <Muted>Deposit instructions could not be loaded.</Muted>
      ) : (
        <Muted>Loading…</Muted>
      )}
    </Section>
  );
}

import { useState } from "react";
import { skipToken } from "@reduxjs/toolkit/query";
import { Link, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { LedgerCheckTabs } from "@/features/ledgerCheck/LedgerCheckTabs";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useGetLedgerCheckQuery,
  type LedgerAccountRef,
  type LedgerCheckAccount,
  type LedgerCheckHolding,
  type LedgerCheckUnitRegister,
} from "@/features/ledgerCheck/ledgerApi";
import {
  agreesSentence,
  beforeYouClose,
  cashClosed,
  cashCustodial,
  cashOpen,
  costDiffersSentence,
  faultClosed,
  faultCustodial,
  faultOpen,
  firstStepOnly,
  noCashBelowZero,
  rowDiffersSentence,
  checkFailed,
  checkForbidden,
  checking,
  checkNote,
  checkNotFound,
  difference,
  faultText,
  figure,
  guidOrUndefined,
  leftOutSentence,
  money,
  none,
  noRow,
  quantity,
  readLine,
  rowDiffers,
  stepsButton,
  typeLabel,
  unitRegistersDiffer,
} from "@/features/ledgerCheck/ledgerText";
import { FundLink } from "@/features/managedFunds/fundOfRecord";
import { formatUnits } from "@/features/managedFunds/units";
import { isBookedInClosedPeriod } from "@/features/periodClose/closedPeriod";
import { problemStatus } from "@/features/statementLines/statementLineLabels";
import { useGetTenantByCodeQuery } from "@/shared/api/api";
import { formatInstant } from "@/shared/time/instant";

/** LC2: the Tenant item is read again when the page opens, for its `id` and its `closedThrough` (CL15). */
function useFreshTenant() {
  const tenantCode = useAppSelector((state) => state.session.currentUser?.tenantCode);
  const query = useGetTenantByCodeQuery(tenantCode ?? "", { skip: !tenantCode, refetchOnMountOrArgChange: true });
  return query.isFetching ? undefined : query.data;
}

/** The holdings of the answer in one group per Account, in the order of the answer (ledger-check R27). */
function groupsOf(holdings: LedgerCheckHolding[]) {
  const groups: { account: LedgerAccountRef; holdings: LedgerCheckHolding[] }[] = [];
  for (const holding of holdings) {
    const group = groups.find((candidate) => candidate.account.id === holding.account.id);
    if (group) {
      group.holdings.push(holding);
    } else {
      groups.push({ account: holding.account, holdings: [holding] });
    }
  }
  return groups;
}

function StatusCell({ holding }: { holding: LedgerCheckHolding }) {
  if (holding.status === "Fault" && holding.fault) {
    return (
      <div className="flex flex-col gap-1">
        <p className="text-destructive">{faultText(holding.fault.sequence, holding.fault.kind)}</p>
        <Link to={`/transactions/${holding.fault.transactionId}`} className={recordLinkClass}>
          Open
        </Link>
      </div>
    );
  }
  return (
    <div className="flex flex-col gap-1">
      {holding.status === "CostDiffers" ? <p>Cost differs</p> : null}
      {!holding.projectionAgrees ? <p>{rowDiffers}</p> : null}
    </div>
  );
}

const custodial = (account: LedgerAccountRef) => account.custodyMode === "Custodial";

/** LC6: what to do about a holding; the first row of the table that applies. */
function HoldingSentence({ holding, closedThrough }: { holding: LedgerCheckHolding; closedThrough: string | null }) {
  if (holding.status === "Fault" && holding.fault) {
    if (custodial(holding.account)) {
      return <p className="text-sm">{faultCustodial}</p>;
    }
    if (closedThrough && isBookedInClosedPeriod(holding.fault.bookedAt, closedThrough)) {
      return (
        <p className="text-sm">
          {faultClosed(closedThrough)}{" "}
          <Link to="/period-close" className={recordLinkClass}>
            Period close
          </Link>
        </p>
      );
    }
    return <p className="text-sm">{faultOpen(holding.fault.bookedAt)}</p>;
  }
  if (!holding.projectionAgrees) {
    return <p className="text-sm">{rowDiffersSentence}</p>;
  }
  if (holding.status === "CostDiffers") {
    return <p className="text-sm">{costDiffersSentence}</p>;
  }
  return null;
}

/** LC8: what to do about cash below 0; the first row of the table that applies. */
function cashSentence(row: LedgerCheckAccount, closedThrough: string | null) {
  if (custodial(row.account)) {
    return cashCustodial;
  }
  if (closedThrough && isBookedInClosedPeriod(row.firstBelowZero.bookedAt, closedThrough)) {
    return cashClosed(closedThrough);
  }
  return cashOpen(row.firstBelowZero.bookedAt);
}

/** LC8: the Accounts whose cash was below 0, in the order of the answer. */
function CashBelowZero({ accounts, closedThrough }: { accounts: LedgerCheckAccount[]; closedThrough: string | null }) {
  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-lg font-semibold">Cash below 0</h2>
      {accounts.length === 0 ? (
        <Muted>{noCashBelowZero}</Muted>
      ) : (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Cash below 0">
                <TableHeader>
                  <TableRow>
                    <TableHead>Account</TableHead>
                    <TableHead numeric>Balance now</TableHead>
                    <TableHead>First step below 0</TableHead>
                    <TableHead numeric>Amount</TableHead>
                    <TableHead numeric>Balance after</TableHead>
                    <TableHead>What to do</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {accounts.map((row) => (
                    <TableRow key={row.account.id}>
                      <TableCell>
                        <Link to={`/accounts/${row.account.id}`} className={recordLinkClass}>
                          {row.account.name}
                        </Link>
                        <span className="block text-xs text-muted-foreground">{row.account.custodyMode}</span>
                        <FundLink record={row.account} />
                      </TableCell>
                      <TableCell numeric>{money(row.balance, row.account.currency)}</TableCell>
                      <TableCell>
                        <span className="block">{formatInstant(row.firstBelowZero.bookedAt)}</span>
                        <span className="block">{typeLabel(row.firstBelowZero.type)}</span>
                        <Link to={`/transactions/${row.firstBelowZero.transactionId}`} className={recordLinkClass}>
                          Open
                        </Link>
                      </TableCell>
                      <TableCell numeric>{money(row.firstBelowZero.amount, row.account.currency)}</TableCell>
                      <TableCell numeric>
                        <span className="text-destructive">
                          {money(row.firstBelowZero.balanceAfter, row.account.currency)}
                        </span>
                      </TableCell>
                      <TableCell className="whitespace-normal">{cashSentence(row, closedThrough)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Muted>{firstStepOnly}</Muted>
        </>
      )}
    </section>
  );
}

/** adviser-portal-managed-funds FU41: the Accounts whose units on the register of a fund are not the units they hold. */
function UnitRegisters({ rows }: { rows: LedgerCheckUnitRegister[] }) {
  return rows.length === 0 ? null : (
    <section className="flex flex-col gap-3">
      <h2 className="text-lg font-semibold">Unit registers that differ</h2>
      <p className="text-sm">{unitRegistersDiffer}</p>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Unit registers that differ">
            <TableHeader>
              <TableRow>
                <TableHead>Fund</TableHead>
                <TableHead>Unit</TableHead>
                <TableHead>Account</TableHead>
                <TableHead numeric>Units on the register</TableHead>
                <TableHead numeric>Units held</TableHead>
                <TableHead numeric>Difference</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.map((row) => (
                <TableRow key={`${row.instrument.id}-${row.account.id}`}>
                  <TableCell>
                    <Link to={`/managed-funds/${row.managedFund.id}`} className={recordLinkClass}>{row.managedFund.name}</Link>
                  </TableCell>
                  <TableCell>{row.instrument.symbol}</TableCell>
                  <TableCell>
                    <Link to={`/accounts/${row.account.id}`} className={recordLinkClass}>{row.account.name}</Link>
                  </TableCell>
                  <TableCell numeric>{formatUnits(row.registerUnits)}</TableCell>
                  <TableCell numeric>{formatUnits(row.holdingQuantity)}</TableCell>
                  <TableCell numeric>{formatUnits(row.difference)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </section>
  );
}

/** LC7: every step of the walk, closed until opened. */
function Steps({ holding }: { holding: LedgerCheckHolding }) {
  const [open, setOpen] = useState(false);
  const currency = holding.instrument.quoteCurrency;
  return (
    <div className="flex flex-col gap-2">
      <div>
        <Button type="button" variant="outline" size="sm" onClick={() => setOpen(!open)}>
          {open ? "Hide the steps" : stepsButton(holding.steps.length)}
        </Button>
      </div>
      {open ? (
        <Table aria-label={`Steps of ${holding.instrument.symbol} in ${holding.account.name}`}>
          <TableHeader>
            <TableRow>
              <TableHead>Step</TableHead>
              <TableHead>Booked</TableHead>
              <TableHead>Type</TableHead>
              <TableHead>Transaction</TableHead>
              <TableHead numeric>Quantity</TableHead>
              <TableHead numeric>Stored cost</TableHead>
              <TableHead numeric>Should carry</TableHead>
              <TableHead numeric>Quantity after</TableHead>
              <TableHead numeric>Cost after</TableHead>
              <TableHead>Note</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {holding.steps.map((step) => (
              <TableRow key={step.sequence}>
                <TableCell>{step.sequence}</TableCell>
                <TableCell>{formatInstant(step.bookedAt)}</TableCell>
                <TableCell>{typeLabel(step.type)}</TableCell>
                <TableCell>
                  <Link to={`/transactions/${step.transactionId}`} className={recordLinkClass}>
                    Open
                  </Link>
                </TableCell>
                <TableCell numeric>{quantity(step.quantity)}</TableCell>
                <TableCell numeric>{money(step.cost, currency)}</TableCell>
                <TableCell numeric>{step.expectedCost === null ? none : money(step.expectedCost, currency)}</TableCell>
                <TableCell numeric>{quantity(step.quantityAfter)}</TableCell>
                <TableCell numeric>{step.costAfter === null ? none : money(step.costAfter, currency)}</TableCell>
                <TableCell>
                  {holding.fault?.sequence === step.sequence ? "Fault" : step.differs ? "Differs" : ""}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      ) : null}
      {holding.leftOutLegs > 0 ? <Muted>{leftOutSentence(holding.leftOutLegs)}</Muted> : null}
    </div>
  );
}

function HoldingGroup({
  account,
  holdings,
  closedThrough,
}: {
  account: LedgerAccountRef;
  holdings: LedgerCheckHolding[];
  closedThrough: string | null;
}) {
  return (
    <Card>
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
          <Link to={`/accounts/${account.id}`} className={`${recordLinkClass} text-base`}>
            {account.name}
          </Link>
          <FundLink record={account} />
          <span className="text-sm text-muted-foreground">{account.custodyMode}</span>
          <span className="text-sm text-muted-foreground">{account.currency}</span>
          <Link to={`/ledger-check?accountId=${account.id}`} className={`${recordLinkClass} text-sm`}>
            Only this account
          </Link>
        </div>
        <Table aria-label={`Holdings of ${account.name}`}>
          <TableHeader>
            <TableRow>
              <TableHead>Instrument</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Stored</TableHead>
              <TableHead>Holdings row</TableHead>
              <TableHead>In date order</TableHead>
              <TableHead>Difference</TableHead>
              <TableHead numeric>Sales that differ</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {holdings.map((holding) => {
              const currency = holding.instrument.quoteCurrency;
              return (
                <TableRow key={holding.instrument.id}>
                  <TableCell>
                    <span className="font-medium">{holding.instrument.symbol}</span>
                    <span className="block text-xs text-muted-foreground">{holding.instrument.name}</span>
                  </TableCell>
                  <TableCell className="whitespace-normal">
                    <StatusCell holding={holding} />
                  </TableCell>
                  <TableCell>{figure(holding.legs, currency)}</TableCell>
                  <TableCell>
                    {holding.projection ? (
                      <span className={holding.projectionAgrees ? undefined : "text-destructive"}>
                        {figure(holding.projection, currency)}
                      </span>
                    ) : (
                      noRow
                    )}
                  </TableCell>
                  <TableCell>{figure(holding.walk, currency)}</TableCell>
                  <TableCell>{difference(holding.costDifference, currency)}</TableCell>
                  <TableCell numeric>{holding.differingLegs}</TableCell>
                  <TableCell>
                    <Link
                      to={`/ledger-replays?accountId=${holding.account.id}&instrumentId=${holding.instrument.id}`}
                      className={recordLinkClass}
                    >
                      Records
                    </Link>
                  </TableCell>
                </TableRow>
              );
            })}
          </TableBody>
        </Table>
        {holdings.map((holding) => (
          <div key={holding.instrument.id} className="flex flex-col gap-2 border-t pt-3">
            <p className="text-sm font-medium">{`${holding.instrument.symbol} in ${account.name}`}</p>
            <HoldingSentence holding={holding} closedThrough={closedThrough} />
            <Steps holding={holding} />
          </div>
        ))}
      </CardContent>
    </Card>
  );
}

/**
 * LC10: the faults and the cash steps that are not booked in the closed period. A cost that differs is not counted:
 * a ledger repair is not stopped by a close date (period-close R26).
 */
function BeforeYouClose({
  holdings,
  accounts,
  closedThrough,
}: {
  holdings: LedgerCheckHolding[];
  accounts: LedgerCheckAccount[];
  closedThrough: string | null;
}) {
  const faults = holdings.filter(
    (holding) => holding.fault !== null && !isBookedInClosedPeriod(holding.fault.bookedAt, closedThrough),
  ).length;
  const cash = accounts.filter((row) => !isBookedInClosedPeriod(row.firstBelowZero.bookedAt, closedThrough)).length;
  const sentence = beforeYouClose(faults, cash);
  return sentence ? (
    <div className="rounded-md bg-status-attention p-3 text-sm text-status-attention-foreground">
      <p className="font-medium">Before you close</p>
      <p>{sentence}</p>
    </div>
  ) : null;
}

/** adviser-portal-ledger-check LC2–LC12: the ledger check of the firm. TenantAdmin. */
export function LedgerCheckPage() {
  const [params] = useSearchParams();
  const accountId = guidOrUndefined(params.get("accountId"));
  const tenant = useFreshTenant();
  const query = useGetLedgerCheckQuery(tenant ? { tenantId: tenant.id, accountId } : skipToken, {
    refetchOnMountOrArgChange: true,
  });
  const data = query.isFetching ? undefined : query.data;
  const status = problemStatus(query.error);
  const scopeName = data?.holdings[0]?.account.name ?? data?.accounts[0]?.account.name;
  const closedThrough = tenant?.closedThrough ?? null;

  return (
    <Page>
      <PageHeading title="Ledger check" />
      <LedgerCheckTabs />
      <Muted>{checkNote}</Muted>
      <div className="flex flex-wrap items-center gap-3 text-sm">
        <Button type="button" variant="outline" size="sm" onClick={() => void query.refetch()} disabled={!tenant}>
          Check again
        </Button>
        <Link to="/period-close" className={recordLinkClass}>
          Period close
        </Link>
      </div>
      {accountId ? (
        <div className="flex flex-wrap items-baseline gap-3 text-sm">
          <p>{scopeName ? `Account ${scopeName} only` : "One account only"}</p>
          <Link to="/ledger-check" className={recordLinkClass}>
            All accounts
          </Link>
        </div>
      ) : (
        <p className="text-sm">All accounts</p>
      )}
      {!tenant || query.isFetching ? (
        <Muted>{checking}</Muted>
      ) : query.isError ? (
        <Muted>{status === 403 ? checkForbidden : status === 404 ? checkNotFound : checkFailed}</Muted>
      ) : data ? (
        <>
          <div className="flex flex-col gap-1 text-sm">
            <p>{readLine(formatInstant(data.ledgerReadAt), data.checked)}</p>
            <p>{tenant.closedThrough ? `Closed through ${tenant.closedThrough} UTC.` : "No period is closed."}</p>
          </div>
          {data.agrees ? (
            <p className="text-sm">{agreesSentence}</p>
          ) : (
            <>
              <BeforeYouClose holdings={data.holdings} accounts={data.accounts} closedThrough={closedThrough} />
              {groupsOf(data.holdings).map((group) => (
                <HoldingGroup
                  key={group.account.id}
                  account={group.account}
                  holdings={group.holdings}
                  closedThrough={closedThrough}
                />
              ))}
              <UnitRegisters rows={data.unitRegisters} />
              <CashBelowZero accounts={data.accounts} closedThrough={closedThrough} />
            </>
          )}
        </>
      ) : null}
    </Page>
  );
}

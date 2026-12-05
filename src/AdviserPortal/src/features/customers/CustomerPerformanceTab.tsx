import { useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import { useAppDispatch } from "@/app/hooks";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type Account, accountsApi, useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { incompleteReason } from "@/features/dashboard/valuationText";
import {
  type CustomerPerformance,
  type CustomerPerformanceDay,
  useGetCustomerPerformanceQuery,
} from "@/features/performance/performanceApi";
import { type PeriodChoice, periodFrom } from "@/features/performance/periods";
import {
  badRequestMessage,
  PerformanceBody,
  PerformanceCards,
  ValueAndReturnSection,
} from "@/features/performance/ValueAndReturn";
import { formatAmount } from "@/shared/format/money";
import { formatReturn } from "@/shared/format/percent";

const accountsPageSize = 100;
const months = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

/**
 * adviser-portal-performance "The tab Performance" (RT14–RT17): the section "Value and return" for the Custodial
 * accounts of a Customer together, opened on "Since the first day", then the return of each month and of each account.
 */
export function CustomerPerformanceTab() {
  const { id = "" } = useParams();
  const [choice, setChoice] = useState<PeriodChoice>("Since the first day");
  // The first read sends no date: no other read gives the last valued day of a Customer (point 4).
  const first = useGetCustomerPerformanceQuery({ id }, { skip: !id });
  const valuedThrough = first.data?.valuedThrough ?? null;
  const from = valuedThrough ? periodFrom(choice, valuedThrough) : undefined;
  const read = useGetCustomerPerformanceQuery({ id, from }, { skip: !id || (choice !== "Since the first day" && !valuedThrough) });
  const accounts = useAllAccounts(id);
  const currencies = useGetCurrenciesQuery();
  const places = (code: string | undefined) => currencies.data?.find((currency) => currency.code === code)?.decimalPlaces;

  const performance = read.currentData?.status === "Ok" ? read.currentData : undefined;
  const currency = performance?.currency ?? first.data?.currency;
  const external = accounts?.filter((item) => item.custodyMode === "External") ?? [];
  const sentence = currency ? (
    <div className="flex flex-col gap-1">
      <Muted>{`In ${currency}, at each day's exchange rate. Custodial accounts only.`}</Muted>
      {external.length > 0 ? (
        <Muted>{`Not counted: ${external.map((item) => item.name).join(", ")} (External).`}</Muted>
      ) : null}
    </div>
  ) : null;

  // A Customer with no Custodial account, or none valued yet, has a sentence in place of the periods (RT14).
  const status = first.data?.status;
  const unvalued =
    status === "NoCustodialAccount"
      ? "This customer has no Custodial account. A return is worked out for Custodial accounts only."
      : status === "NotValued"
        ? "Not valued yet. The first value appears two days after an account was opened."
        : null;

  return (
    <div className="flex flex-col gap-6">
      <ValueAndReturnSection
        choice={choice}
        onChoose={unvalued ? undefined : setChoice}
        enabled={(item) => item === "Since the first day" || valuedThrough !== null}
        sentence={unvalued ? null : sentence}
        error={read.isError ? badRequestMessage(read.error) : null}
      >
        {unvalued ? (
          <Muted>{unvalued}</Muted>
        ) : (
          <PerformanceBody
            read={read}
            cards={
              performance ? (
                <PerformanceCards
                  performance={performance}
                  choice={choice}
                  decimalPlaces={places(performance.currency)}
                  reasonOf={(day) => incompleteReason(day as CustomerPerformanceDay) ?? ""}
                />
              ) : null
            }
          />
        )}
      </ValueAndReturnSection>
      {performance ? (
        <>
          <EachMonth performance={performance} decimalPlaces={places(performance.currency)} />
          <EachAccount performance={performance} accounts={accounts} places={places} />
        </>
      ) : null}
    </div>
  );
}

/** RT17: every account of the Customer, of every status, read page by page; undefined until every page has come. */
function useAllAccounts(customerId: string): Account[] | undefined {
  const dispatch = useAppDispatch();
  const first = useGetAccountsQuery({ customerId, page: 1, pageSize: accountsPageSize }, { skip: !customerId });
  const [rest, setRest] = useState<{ key: string; items: Account[] } | null>(null);
  const data = first.data;

  useEffect(() => {
    if (!data || data.totalCount <= accountsPageSize) {
      return;
    }
    const pages = Math.ceil(data.totalCount / accountsPageSize);
    const reads = Array.from({ length: pages - 1 }, (_, index) =>
      dispatch(accountsApi.endpoints.getAccounts.initiate({ customerId, page: index + 2, pageSize: accountsPageSize })),
    );
    let live = true;
    void Promise.all(reads.map((request) => request.unwrap()))
      .then((lists) => {
        if (live) {
          setRest({ key: customerId, items: lists.flatMap((list) => list.items) });
        }
      })
      .catch(() => undefined);
    return () => {
      live = false;
      for (const request of reads) {
        request.unsubscribe();
      }
    };
  }, [data, customerId, dispatch]);

  if (!data) {
    return undefined;
  }
  if (data.totalCount <= accountsPageSize) {
    return data.items;
  }
  return rest?.key === customerId ? [...data.items, ...rest.items] : undefined;
}

/** A return with a sign and two decimals, or "Not available". */
function figure(value: number | null): string {
  return value === null ? "Not available" : formatReturn(value);
}

/** RT16: "June 2026", the return of each month, and its notes. */
function EachMonth({ performance, decimalPlaces }: { performance: CustomerPerformance; decimalPlaces?: number }) {
  const amount = (value: number | null) => (value === null ? "Not available" : formatAmount(value, decimalPlaces));
  return (
    <Section title="Each month">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Month</TableHead>
                <TableHead numeric>Value at the end</TableHead>
                <TableHead numeric>Money in</TableHead>
                <TableHead numeric>Money out</TableHead>
                <TableHead numeric>Advisory fees</TableHead>
                <TableHead numeric>After advisory fees</TableHead>
                <TableHead numeric>Before advisory fees</TableHead>
                <TableHead numeric>To date, after advisory fees</TableHead>
                <TableHead>Note</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {performance.months.map((month) => {
                const notes = [
                  month.through === null ? "No day of this month could be used." : null,
                  month.through !== null && month.through < month.to ? `Up to ${month.through}.` : null,
                  month.approximate ? "Approximate." : null,
                ].filter((note): note is string => note !== null);
                return (
                  <TableRow key={month.month}>
                    <TableCell>{`${months[Number(month.month.slice(5, 7)) - 1]} ${month.month.slice(0, 4)}`}</TableCell>
                    <TableCell numeric>{amount(month.endValue)}</TableCell>
                    <TableCell numeric>{amount(month.moneyIn)}</TableCell>
                    <TableCell numeric>{amount(month.moneyOut)}</TableCell>
                    <TableCell numeric>{amount(month.advisoryFees)}</TableCell>
                    <TableCell numeric>{figure(month.net.returnPercent)}</TableCell>
                    <TableCell numeric>{figure(month.gross.returnPercent)}</TableCell>
                    <TableCell numeric>{figure(month.net.toDatePercent)}</TableCell>
                    <TableCell>{notes.join(" ")}</TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Muted>A return of a month is time-weighted. The returns of the months, linked, give the return of the period.</Muted>
    </Section>
  );
}

/** The label of a status that left a return of an account out, as the report has it. */
const statusLabels: Record<string, string> = {
  OpeningIncomplete: "No value at the start",
  ClosingIncomplete: "No value at the end",
  FlowNotValued: "A payment has no value",
  NoCapital: "Nothing invested",
  NoSolution: "No rate fits",
};

function accountFigure(value: number | null, status: string): string {
  return value === null ? `Not available (${statusLabels[status] ?? status})` : formatReturn(value);
}

/** RT17: the return of each account beside the total, each in its own currency and over its own days. */
function EachAccount({
  performance,
  accounts,
  places,
}: {
  performance: CustomerPerformance;
  accounts: Account[] | undefined;
  places: (code: string) => number | undefined;
}) {
  return (
    <Section title="Each account">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Account</TableHead>
                <TableHead>Currency</TableHead>
                <TableHead>Period</TableHead>
                <TableHead numeric>Value at the end</TableHead>
                <TableHead numeric>Time-weighted, after advisory fees</TableHead>
                <TableHead numeric>Time-weighted, before advisory fees</TableHead>
                <TableHead numeric>Money-weighted, after advisory fees</TableHead>
                <TableHead numeric>Money-weighted, before advisory fees</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {performance.accounts.map((entry) => {
                const name = accounts?.find((item) => item.id === entry.accountId)?.name;
                const { timeWeighted: tw, moneyWeighted: mw } = entry;
                return (
                  <TableRow key={entry.accountId}>
                    <TableCell>
                      {name ? (
                        <Link to={`/accounts/${entry.accountId}`} className={recordLinkClass}>
                          {name}
                        </Link>
                      ) : (
                        entry.currency
                      )}
                    </TableCell>
                    <TableCell>{entry.currency}</TableCell>
                    <TableCell>{`${entry.from} to ${entry.to}`}</TableCell>
                    <TableCell numeric>
                      {entry.endValue === null ? "Not available" : formatAmount(entry.endValue, places(entry.currency))}
                    </TableCell>
                    <TableCell numeric>{accountFigure(tw.net.returnPercent, tw.status)}</TableCell>
                    <TableCell numeric>{accountFigure(tw.gross.returnPercent, tw.status)}</TableCell>
                    <TableCell numeric>{accountFigure(mw.net.returnPercent, mw.net.status)}</TableCell>
                    <TableCell numeric>{accountFigure(mw.gross.returnPercent, mw.gross.status)}</TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Muted>
        Each account is in its own currency and over its own days. Money moved between the Customer's accounts is money
        out of one and money in to the other. The figures of the accounts do not add up to the total.
      </Muted>
    </Section>
  );
}

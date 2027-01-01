import { useState } from "react";
import { Link, useSearchParams } from "react-router";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  canReverse,
  ListReverseAction,
  transactionTypeLabel,
} from "@/features/transactions/ReverseTransactionButton";
import {
  useGetTransactionsQuery,
  type Transaction,
  type TransactionCash,
  type TransactionSecurity,
} from "@/features/transactions/transactionsApi";
import { shortDay } from "@/features/orders/orderLabels";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { formatMoney, sumAmounts } from "@/shared/format/money";
import { Pager } from "@/shared/components/Pager";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";
import { useGetAccountQuery, useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { useGetCustomerQuery, useGetCustomersQuery } from "@/features/customers/customersApi";
import { typeWords } from "@/features/transactions/transactionTypes";
import { NameSearchField, type NameSearchRow } from "@/features/transactions/NameSearchField";
import { BookedAtCell } from "@/features/transactions/BookedAtCell";
import { OwnerCell } from "@/features/managedFunds/fundOfRecord";

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** One entry per visible cash leg; a `Fee` leg is labelled "fee" (adviser-portal-fees F13), a `Tax` leg "tax" (D61). */
function cashText(cash: TransactionCash[], places: (code: string) => number | undefined) {
  return cash
    .map((leg) => `${leg.role === "Fee" ? "fee " : leg.role === "Tax" ? "tax " : ""}${formatMoney(leg.amount, leg.currency, places(leg.currency))}`)
    .join(", ");
}

/**
 * interest-run D61, external-income D113: a row with `Tax` legs shows its net, and the tax withheld under it, as a fee
 * is shown on the account page.
 */
function TaxedCash({ cash, places }: { cash: TransactionCash[]; places: (code: string) => number | undefined }) {
  const currency = cash[0]?.currency ?? "";
  const tax = Math.abs(sumAmounts(cash.filter((leg) => leg.role === "Tax").map((leg) => leg.amount)));
  return (
    <>
      {formatMoney(sumAmounts(cash.map((leg) => leg.amount)), currency, places(currency))}
      <p className="text-muted-foreground text-xs">{`incl. tax ${formatMoney(tax, currency, places(currency))}`}</p>
    </>
  );
}

/**
 * names-not-ids B4: the symbol, then the quantity as sent and the cost in the format of its currency
 * (adviser-portal-page-pass PP6).
 */
function securityText(security: TransactionSecurity[], places: (code: string) => number | undefined) {
  return security
    .map((leg) => `${leg.symbol} ${leg.quantity} ${formatMoney(leg.cost, leg.costCurrency, places(leg.costCurrency))}`)
    .join(", ");
}

/** Distinct leg accounts and owners with their names, in leg order (names-not-ids B4). An owner is a Customer or the fund
 * of a fund account (adviser-portal-managed-funds FU36). */
function legOwners(item: Transaction) {
  const legs = [...item.cash, ...item.security];
  const distinct = <T extends { id: string }>(pairs: T[]) => [...new Map(pairs.map((pair) => [pair.id, pair])).values()];
  return {
    accounts: distinct(legs.map((leg) => ({ id: leg.accountId, name: leg.accountName }))),
    owners: distinct(legs.map((leg) => ({ id: leg.managedFundId ?? leg.customerId ?? "", leg }))),
  };
}

/**
 * names-not-ids "The filters of the Transactions list": the text of a filter field. While the field is not being
 * edited it shows the name of the record in the address: the one just chosen, or the one read for it.
 */
function useFilterText(id: string, readName: string | undefined) {
  const [editing, setEditing] = useState<string | null>(null);
  const [chosen, setChosen] = useState<{ id: string; name: string } | null>(null);
  const shown = editing ?? (chosen?.id === id ? chosen.name : id ? (readName ?? "") : "");
  const search = useDebouncedValue(editing?.trim() ?? "", 300);
  return {
    text: shown,
    search: editing === null ? "" : search,
    edit: (text: string) => setEditing(text),
    choose: (row: NameSearchRow) => {
      setChosen({ id: row.id, name: row.name });
      setEditing(null);
    },
  };
}

export function TransactionsListPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const accountId = params.get("accountId") ?? "";
  const customerId = params.get("customerId") ?? "";
  const { data, error } = useGetTransactionsQuery({
    page,
    accountId: accountId || undefined,
    customerId: customerId || undefined,
  });
  const notFound = isNotFound(error);
  const accountRead = useGetAccountQuery(accountId, { skip: !accountId });
  const customerRead = useGetCustomerQuery(customerId, { skip: !customerId });
  const accountFilter = useFilterText(accountId, accountRead.data?.name);
  const customerFilter = useFilterText(customerId, customerRead.data?.name);
  // The Customer search lists the disabled ones too: a disabled Customer has Transactions.
  const customerResults = useGetCustomersQuery(
    { search: customerFilter.search, pageSize: 10 },
    { skip: customerFilter.search === "" },
  );
  // Every status, inside the chosen Customer when there is one (accounts-list-filters R5).
  const accountResults = useGetAccountsQuery(
    { search: accountFilter.search, pageSize: 10, customerId: customerId || undefined },
    { skip: accountFilter.search === "" },
  );
  const customerRows: NameSearchRow[] | null =
    customerFilter.search !== "" && customerResults.data
      ? customerResults.data.items.map((item) => ({ id: item.id, name: item.name, parts: [item.email] }))
      : null;
  const accountRows: NameSearchRow[] | null =
    accountFilter.search !== "" && accountResults.data
      ? accountResults.data.items.map((item) => ({ id: item.id, name: item.name, parts: [item.customerName ?? "", item.currency] }))
      : null;
  const currencies = useGetCurrenciesQuery();
  const places = (code: string) => currencies.data?.find((item) => item.code === code)?.decimalPlaces;

  function updateParam(key: string, value: string | null) {
    const updated = new URLSearchParams(params);
    if (value) {
      updated.set(key, value);
    } else {
      updated.delete(key);
    }
    if (key !== "page") {
      updated.set("page", "1");
    }
    setParams(updated);
  }

  return (
    <Page>
      <PageHeading title="Transactions" />
      <FilterBar>
        <NameSearchField
          id="transactions-account"
          label="Account"
          text={accountFilter.text}
          onTextChange={(text) => {
            accountFilter.edit(text);
            if (text === "" && accountId) {
              updateParam("accountId", null);
            }
          }}
          rows={accountRows}
          onChoose={(row) => {
            accountFilter.choose(row);
            updateParam("accountId", row.id);
          }}
        />
        <NameSearchField
          id="transactions-customer"
          label="Customer"
          text={customerFilter.text}
          onTextChange={(text) => {
            customerFilter.edit(text);
            if (text === "" && customerId) {
              updateParam("customerId", null);
            }
          }}
          rows={customerRows}
          onChoose={(row) => {
            customerFilter.choose(row);
            updateParam("customerId", row.id);
          }}
        />
      </FilterBar>
      {notFound ? <Muted>Not found</Muted> : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Type</TableHead>
                  <TableHead>Booked at</TableHead>
                  <TableHead>Account</TableHead>
                  <TableHead>Customer</TableHead>
                  <TableHead>Cash</TableHead>
                  <TableHead>Security</TableHead>
                  <TableHead>Memo</TableHead>
                  <TableHead>Reverse</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {(data?.items ?? []).map((item) => {
                  const owners = legOwners(item);
                  return (
                    <TableRow key={item.id}>
                      <TableCell>
                        <Link to={`/transactions/${item.id}`} className={recordLinkClass}>
                          {item.corporateAction || item.dividend || item.advisoryFee || item.fundTax ? transactionTypeLabel(item) : typeWords(item.type)}
                        </Link>
                      </TableCell>
                      <TableCell>
                        <BookedAtCell item={item} />
                      </TableCell>
                      <TableCell>
                        <div className="flex flex-col">
                          {owners.accounts.map((account) => (
                            <Link key={account.id} to={`/accounts/${account.id}`} className={recordLinkClass}>
                              {account.name}
                            </Link>
                          ))}
                        </div>
                      </TableCell>
                      <TableCell>
                        <div className="flex flex-col">
                          {owners.owners.map(({ id, leg }) => (
                            <OwnerCell key={id} row={leg} customer={(customerId) => (
                              <Link to={`/customers/${customerId}`} className={recordLinkClass}>
                                {leg.customerName}
                              </Link>
                            )} />
                          ))}
                        </div>
                      </TableCell>
                      <TableCell>
                        {item.cash.some((leg) => leg.role === "Tax")
                          ? <TaxedCash cash={item.cash} places={places} />
                          : cashText(item.cash, places)}
                        {/* D74: a fill that has not settled. */}
                        {item.execution && !item.execution.settledAt ? (
                          <p className="text-muted-foreground text-xs">{`Settles ${shortDay(item.execution.settlementDate)}`}</p>
                        ) : null}
                      </TableCell>
                      <TableCell>{securityText(item.security, places)}</TableCell>
                      <TableCell>{item.memo ?? ""}</TableCell>
                      <TableCell className="whitespace-normal">
                        {canReverse(item) ? <ListReverseAction item={item} /> : null}
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager
        page={page}
        pageSize={20}
        totalCount={data?.totalCount ?? 0}
        onPage={(next) => updateParam("page", String(next))}
      />
    </Page>
  );
}

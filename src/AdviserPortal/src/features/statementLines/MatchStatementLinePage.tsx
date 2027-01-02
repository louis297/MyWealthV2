import { type FormEvent, useState } from "react";
import { useNavigate, useParams } from "react-router";
import { FieldRow, FormActions, Messages, Muted, Page, PageHeading, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { type Account, useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { type Customer, useGetCustomerQuery, useGetCustomersQuery } from "@/features/customers/customersApi";
import { changedSentence } from "@/features/statementLines/StatementLineDetailPage";
import { problemMessages, problemStatus } from "@/features/statementLines/statementLineLabels";
import { useGetStatementLineQuery, useMatchStatementLineMutation } from "@/features/statementLines/statementLinesApi";
import { type MigrationBatchSummary, useGetMigrationBatchesQuery } from "@/features/migrationBatches/migrationBatchesApi";
import { type CorporateAction, useGetCorporateActionsQuery } from "@/features/corporateActions/corporateActionsApi";
import { customersWait, fundWaits } from "@/features/corporateActions/corporateActionText";
import { useGetManagedFundQuery } from "@/features/managedFunds/managedFundsApi";
import { formatMoney } from "@/shared/format/money";

type Mode = "reference" | "customer" | "batch" | "dividend";

/** A dividend that waits for the payment of the pool of the receipt, with what that pool is owed. */
type WaitingDividend = { action: CorporateAction; owed: number };

/**
 * D36: match an unmatched receipt by hand. The account is found by its deposit reference, or by a Customer and
 * then the Customer's Open Custodial accounts in the receipt's currency. A fund's receipt goes to an account of that
 * fund or to a dividend that the fund waits for; once the fund has units, to a dividend only, and the bank's interest always to the
 * account (adviser-portal-managed-funds FU39).
 */
export function MatchStatementLinePage() {
  const { id = "" } = useParams();
  const navigate = useNavigate();
  const line = useGetStatementLineQuery(id, { skip: !id });
  const currencies = useGetCurrenciesQuery();
  const [mode, setMode] = useState<Mode>("reference");
  const [referenceInput, setReferenceInput] = useState("");
  const [reference, setReference] = useState<string | null>(null);
  const [customerInput, setCustomerInput] = useState("");
  const [customerSearch, setCustomerSearch] = useState<string | null>(null);
  const [customer, setCustomer] = useState<Customer | null>(null);
  const [selected, setSelected] = useState<Account | null>(null);
  const [selectedBatch, setSelectedBatch] = useState<MigrationBatchSummary | null>(null);
  const [selectedDividend, setSelectedDividend] = useState<WaitingDividend | null>(null);
  const [note, setNote] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [accountError, setAccountError] = useState<string[]>([]);
  const [match, { isLoading }] = useMatchStatementLineMutation();

  const byReference = useGetAccountsQuery({ depositReference: reference ?? "", pageSize: 20 }, { skip: !reference });
  const customers = useGetCustomersQuery({ search: customerSearch ?? "" }, { skip: customerSearch === null });
  const customerAccounts = useGetAccountsQuery(
    { customerId: customer?.id, custodyMode: "Custodial", pageSize: 100 },
    { skip: !customer },
  );
  const managedFundId = line.data?.managedFundId ?? undefined;
  const fund = useGetManagedFundQuery(managedFundId ?? "", { skip: !managedFundId });
  // fund-dealing R34: no receipt goes to the account of a fund with units but the bank's interest, which is no dividend either.
  const isInterest = line.data?.kind === "Interest";
  const toAccountOnly = !!managedFundId && isInterest;
  const toDividendOnly = !!managedFundId && !isInterest && fund.data?.unit != null;
  const toDividend = toDividendOnly || (!toAccountOnly && mode === "dividend");
  const toFundAccount = !!managedFundId && !toDividend;
  const fundAccounts = useGetAccountsQuery(
    { managedFundId, status: "Open", pageSize: 100 },
    { skip: !toFundAccount || fund.isLoading },
  );
  // migration-batches D83: a receipt can fund one of the firm's Draft migration batches.
  const batches = useGetMigrationBatchesQuery({ status: "Draft" }, { skip: mode !== "batch" });
  // dividends D98: a receipt can be the custodian's payment of a dividend that waits for it.
  const dividends = useGetCorporateActionsQuery({ kind: "Dividend", status: "Effective", pageSize: 100 }, { skip: !toDividend });
  const selectedCustomer = useGetCustomerQuery(selected?.customerId ?? "", {
    skip: !selected || !!managedFundId || selected.customerId === customer?.id,
  });

  if (!line.data || fund.isLoading) {
    return <Muted>{line.isError ? "Not found" : "Loading…"}</Muted>;
  }

  const receipt = line.data;
  const places = currencies.data?.find((item) => item.code === receipt.currency)?.decimalPlaces;
  const inTheCurrency = (accounts: Account[] | undefined) =>
    (accounts ?? []).filter((item) => item.status === "Open" && item.currency === receipt.currency);
  const candidates = managedFundId
    ? toFundAccount ? inTheCurrency(fundAccounts.data?.items) : []
    : mode === "reference" ? byReference.data?.items ?? [] : inTheCurrency(customerAccounts.data?.items);
  const ownerName = receipt.managedFundName ?? (selected?.customerId === customer?.id ? customer?.name : selectedCustomer.data?.name);

  function choose(next: Mode) {
    setMode(next);
    setSelected(null);
    setSelectedBatch(null);
    setSelectedDividend(null);
    setAccountError([]);
  }

  // dividends R26: the receipt pays the Customers, or the one entitlement of the fund whose bank account it is on.
  const waiting = (dividends.data?.items ?? [])
    .filter((action) => action.dividend?.currency === receipt.currency)
    .flatMap((action): WaitingDividend[] => {
      if (managedFundId) {
        const payment = action.fundPayments?.find((item) => item.managedFundId === managedFundId);
        return payment && fundWaits(payment) ? [{ action, owed: payment.expectedAmount }] : [];
      }
      return customersWait(action) ? [{ action, owed: action.payment!.expectedAmount }] : [];
    });
  const owedText = selectedDividend ? formatMoney(selectedDividend.owed, receipt.currency, places) : "";

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!selected && !selectedBatch && !selectedDividend) {
      return;
    }
    try {
      const target = selectedDividend
        ? { corporateActionId: selectedDividend.action.id }
        : selectedBatch ? { migrationBatchId: selectedBatch.id } : { accountId: selected!.id };
      await match({
        id: receipt.id,
        ...target,
        rowVersion: receipt.rowVersion,
        note: note.trim().length > 0 ? note.trim() : null,
      }).unwrap();
      void navigate(`/statement-lines/${receipt.id}`);
    } catch (problem: unknown) {
      if (problemStatus(problem) === 409) {
        setMessages([changedSentence]);
        void line.refetch();
        return;
      }
      const result = problemMessages(problem);
      setAccountError(result.fields.accountid ?? []);
      setMessages([...result.messages, ...Object.entries(result.fields).filter(([key]) => key !== "accountid").flatMap(([, values]) => values)]);
    }
  }

  return (
    <Page className="max-w-lg">
      <PageHeading title="Match receipt" />
      <p className="text-sm">{`${formatMoney(receipt.amount, receipt.currency, places)} from ${receipt.payerName ?? "unknown payer"}, reference ${receipt.reference ?? "none"}`}</p>
      <Messages messages={messages} />
      {managedFundId ? (
        toAccountOnly ? null : toDividendOnly ? (
          <Muted>The fund has units, so this receipt can be matched to a dividend only.</Muted>
        ) : (
          <div className="flex gap-2">
            <Button size="sm" variant={toDividend ? "outline" : "default"} onClick={() => choose("reference")}>
              To an account
            </Button>
            <Button size="sm" variant={toDividend ? "default" : "outline"} onClick={() => choose("dividend")}>
              To a dividend
            </Button>
          </div>
        )
      ) : (
        <div className="flex gap-2">
          <Button size="sm" variant={mode === "reference" ? "default" : "outline"} onClick={() => choose("reference")}>
            By deposit reference
          </Button>
          <Button size="sm" variant={mode === "customer" ? "default" : "outline"} onClick={() => choose("customer")}>
            By customer
          </Button>
          <Button size="sm" variant={mode === "batch" ? "default" : "outline"} onClick={() => choose("batch")}>
            To a migration batch
          </Button>
          <Button size="sm" variant={mode === "dividend" ? "default" : "outline"} onClick={() => choose("dividend")}>
            To a dividend
          </Button>
        </div>
      )}
      <Card>
        <CardContent className="flex flex-col gap-4">
          {toDividend ? (
            <div className="flex flex-col items-start gap-1">
              {dividends.isSuccess && waiting.length === 0 ? (
                <Muted>{`No dividend in ${receipt.currency} waits for ${managedFundId ? `the payment of ${receipt.managedFundName}` : "its payment"}.`}</Muted>
              ) : null}
              {waiting.map((item) => (
                <Button
                  key={item.action.id}
                  type="button"
                  size="sm"
                  variant={selectedDividend?.action.id === item.action.id ? "default" : "outline"}
                  onClick={() => { setSelectedDividend(item); setAccountError([]); }}
                >
                  {`${item.action.instrument.symbol} · owed ${formatMoney(item.owed, receipt.currency, places)} · ex ${item.action.exDate}`}
                </Button>
              ))}
            </div>
          ) : managedFundId ? null : mode === "batch" ? (
            <div className="flex flex-col items-start gap-1">
              {batches.isSuccess && (batches.data?.items ?? []).length === 0 ? <Muted>No migration batch is a draft.</Muted> : null}
              {(batches.data?.items ?? []).map((item) => (
                <Button
                  key={item.id}
                  type="button"
                  size="sm"
                  variant={selectedBatch?.id === item.id ? "default" : "outline"}
                  onClick={() => { setSelectedBatch(item); setAccountError([]); }}
                >
                  {`${item.name} · ${item.previousProvider} · as at ${item.asOfDate}`}
                </Button>
              ))}
            </div>
          ) : mode === "reference" ? (
            <FieldRow>
              <TextField
                id="match-reference"
                width="long"
                label="Deposit reference"
                value={referenceInput}
                onChange={(event) => setReferenceInput(event.target.value)}
              />
              <Button type="button" onClick={() => { setSelected(null); setReference(referenceInput.trim() || null); }}>
                Find
              </Button>
            </FieldRow>
          ) : (
            <>
              <FieldRow>
                <TextField
                  id="match-customer"
                  width="long"
                  label="Customer"
                  value={customerInput}
                  onChange={(event) => setCustomerInput(event.target.value)}
                />
                <Button type="button" onClick={() => { setCustomer(null); setSelected(null); setCustomerSearch(customerInput.trim()); }}>
                  Search
                </Button>
              </FieldRow>
              {!customer ? (
                <div className="flex flex-col items-start gap-1">
                  {(customers.data?.items ?? []).map((item) => (
                    <Button key={item.id} type="button" size="sm" variant="ghost" onClick={() => setCustomer(item)}>
                      {`${item.name} (${item.email})`}
                    </Button>
                  ))}
                </div>
              ) : (
                <p className="text-sm">{`Customer: ${customer.name}`}</p>
              )}
            </>
          )}
          {toFundAccount && fundAccounts.isSuccess && candidates.length === 0 ? (
            <Muted>{`${receipt.managedFundName} has no open account in ${receipt.currency}.`}</Muted>
          ) : null}
          {mode === "reference" && reference && byReference.isSuccess && candidates.length === 0 ? (
            <Muted>No account has this deposit reference.</Muted>
          ) : null}
          {mode === "customer" && customer && customerAccounts.isSuccess && candidates.length === 0 ? (
            <Muted>{`This customer has no open Custodial account in ${receipt.currency}.`}</Muted>
          ) : null}
          <div className="flex flex-col items-start gap-1">
            {candidates.map((item) => (
              <Button
                key={item.id}
                type="button"
                size="sm"
                variant={selected?.id === item.id ? "default" : "outline"}
                onClick={() => { setSelected(item); setAccountError([]); }}
              >
                {`${item.name} · ${item.currency} · ${item.depositReference ?? ""}`}
              </Button>
            ))}
          </div>
          {accountError.length > 0 ? <p className="text-sm text-destructive">{accountError.join(" ")}</p> : null}
          {selected || selectedBatch || selectedDividend ? (
            <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
              <TextField id="match-note" width="full" label="Note" value={note} maxLength={200} onChange={(event) => setNote(event.target.value)} />
              {selectedDividend && selectedDividend.owed !== receipt.amount ? (
                <p className="text-sm text-status-attention-foreground">
                  {`The custodian paid ${formatMoney(receipt.amount, receipt.currency, places)} and ${managedFundId
                    ? `the fund is owed ${owedText}. Matching books ${owedText} on the fund's account.`
                    : `the customers are owed ${owedText}. Matching pays the customers in full.`}`}
                </p>
              ) : null}
              <p className="text-sm font-medium">
                {selectedDividend
                  ? `Pay the dividend of ${selectedDividend.action.instrument.symbol} with ${formatMoney(receipt.amount, receipt.currency, places)}.`
                  : selectedBatch
                  ? `Add ${formatMoney(receipt.amount, receipt.currency, places)} to ${selectedBatch.name} as its funding.`
                  : `Credit ${formatMoney(receipt.amount, receipt.currency, places)} to ${selected!.name} of ${ownerName ?? "…"}.`}
              </p>
              <FormActions>
                <Button type="submit" disabled={isLoading}>
                  Confirm match
                </Button>
              </FormActions>
            </form>
          ) : null}
        </CardContent>
      </Card>
    </Page>
  );
}

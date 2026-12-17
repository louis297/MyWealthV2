import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import {
  useCompleteLinkMutation,
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  noPerson,
} from "@/features/dueDiligence/dueDiligenceApi";
import { legalName, mechanismLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute, partyRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useGetTransactionsQuery, type Transaction } from "@/features/transactions/transactionsApi";
import { Pager } from "@/shared/components/Pager";
import { formatMoney } from "@/shared/format/money";
import { cn } from "cn";

const fieldNames = ["Link", "Receipt", "Note"];

/** A deposit that may be the receipt of a first payment: from a bank statement line, neither a Reversal nor reversed. */
function isReceipt(transaction: Transaction) {
  return Boolean(transaction.bankReceipt) && !transaction.originalTransactionId && !transaction.reversedByTransactionId;
}

function depositLabel(transaction: Transaction, places: (currency: string) => number | undefined) {
  const leg = transaction.cash.find((item) => item.role === "Principal") ?? transaction.cash[0];
  return [
    transaction.bankReceipt?.valueDate,
    leg ? formatMoney(leg.amount, leg.currency, places(leg.currency)) : null,
    leg?.accountName,
    transaction.bankReceipt?.payerName ?? "no payer name",
    transaction.bankReceipt?.payerAccount ?? "no payer account",
  ]
    .filter((part) => part)
    .join(", ");
}

/**
 * adviser-portal-due-diligence-identity-checks "The deposits": the deposits of the Customer, newest first with the
 * server's pager, that came from a bank statement line. The form marks none and compares nothing (R29, R31, point 7).
 */
function Deposits({
  customerId,
  name,
  receipt,
  onChoose,
  messages,
}: {
  customerId: string;
  name: string;
  receipt: string | null | undefined;
  onChoose: (transaction: Transaction | null) => void;
  messages?: string[];
}) {
  const [page, setPage] = useState(1);
  const list = useGetTransactionsQuery({ customerId, type: "TransferIn", page });
  const currencies = useGetCurrenciesQuery();
  const places = (code: string) => currencies.data?.find((currency) => currency.code === code)?.decimalPlaces;
  const items = (list.data?.items ?? []).filter(isReceipt);
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-2 text-sm font-medium">Deposit</legend>
      <p className="text-sm">{`The record names ${name}. Is this payer account in that person's name?`}</p>
      {list.isLoading ? <Muted>Loading…</Muted> : null}
      {!list.isLoading && items.length === 0 ? <Muted>No deposit from a bank statement line yet.</Muted> : null}
      {items.map((transaction) => (
        <div key={transaction.id} className="flex items-start gap-2 text-sm">
          <input
            id={`dd-receipt-${transaction.id}`}
            type="radio"
            name="dd-receipt"
            className="mt-0.5 size-4 shrink-0 accent-primary"
            checked={receipt === transaction.id}
            onChange={() => onChoose(transaction)}
          />
          <label htmlFor={`dd-receipt-${transaction.id}`}>{depositLabel(transaction, places)}</label>
        </div>
      ))}
      <div className="flex items-start gap-2 text-sm">
        <input
          id="dd-receipt-none"
          type="radio"
          name="dd-receipt"
          className="mt-0.5 size-4 shrink-0 accent-primary"
          checked={receipt === null}
          onChange={() => onChoose(null)}
        />
        <label htmlFor="dd-receipt-none">No deposit: I say how I know in the note</label>
      </div>
      {list.data && list.data.totalCount > list.data.pageSize ? (
        <Pager page={page} pageSize={list.data.pageSize} totalCount={list.data.totalCount} onPage={setPage} />
      ) : null}
      <p className="text-xs text-muted-foreground">
        The platform shows the last four characters of the payer account and the name the paying bank sent. It cannot tell at which bank the account
        is. The platform keeps a copy of these as they are today.
      </p>
      <FieldMessages messages={messages} />
    </fieldset>
  );
}

/**
 * adviser-portal-due-diligence-identity-checks "The form of a link": completing the open link of an electronic
 * verification, with the day and, for a first payment, the choice of a deposit. `?party=` returns to that party's page.
 */
export function LinkForm() {
  const { id = "", verificationId = "" } = useParams();
  const [search] = useSearchParams();
  const partyParam = search.get("party");
  const navigate = useNavigate();
  const record = useGetDueDiligenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const evidence = useGetEvidenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const [complete, saving] = useCompleteLinkMutation();
  const [completedOn, setCompletedOn] = useState("");
  // `undefined`: nothing chosen yet; `null`: "No deposit".
  const [receipt, setReceipt] = useState<string | null | undefined>(undefined);
  const [note, setNote] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);

  const back = partyParam ? partyRoute(id, partyParam) : dueDiligenceRoute(id);
  if (record.isError || evidence.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || !evidence.data) {
    return <Muted>Loading…</Muted>;
  }
  const owner = evidence.data.parties.find((party) => party.verifications.some((item) => item.id === verificationId));
  const verification = owner?.verifications.find((item) => item.id === verificationId);
  const link = verification?.link;
  if (!owner || !verification || verification.withdrawn || !link || !link.open) {
    return (
      <Section title="Complete the link">
        <p className="text-sm">This verification has no open link.</p>
        <p className="text-sm">
          <Link to={back} className={recordLinkClass}>
            Back
          </Link>
        </p>
      </Section>
    );
  }
  const firstPayment = link.mechanism === "FirstPayment";
  const person = record.data.parties.find((party) => party.id === owner.id)?.person ?? noPerson;
  const noteRequired = firstPayment && !receipt;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    try {
      await complete({
        customerId: id,
        verificationId,
        body: { completedOn, note: note.trim() || null, receipt: firstPayment ? (receipt ?? null) : null },
      }).unwrap();
      void navigate(back);
    } catch (error: unknown) {
      setProblems(problemsOf(error, fieldNames));
    }
  }

  const fields = problems.fields;
  return (
    <Section title="Complete the link">
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <p className="text-sm">{mechanismLabel(link.mechanism)}</p>
            <TextField id="dd-link-completed-on" width="short" type="date" label="Done on" value={completedOn} onChange={(event) => setCompletedOn(event.target.value)} />
            <FieldMessages messages={fields.Link} />
            {firstPayment ? (
              <Deposits
                customerId={id}
                name={legalName(person)}
                receipt={receipt}
                messages={fields.Receipt}
                onChoose={(transaction) => {
                  setReceipt(transaction ? transaction.id : null);
                  // The value date of the deposit, which the person may change.
                  if (transaction?.bankReceipt) {
                    setCompletedOn(transaction.bankReceipt.valueDate);
                  }
                }}
              />
            ) : null}
            <Field width="full">
              <FieldLabel htmlFor="dd-link-completion-note">{noteRequired ? "Note (required)" : "Note"}</FieldLabel>
              <Textarea id="dd-link-completion-note" value={note} maxLength={1000} onChange={(event) => setNote(event.target.value)} />
              <FieldMessages messages={fields.Note} />
            </Field>
            {completedOn ? <p className="text-sm font-medium">{`You are stating that this link was made on ${completedOn}.`}</p> : null}
            <p className="text-xs text-muted-foreground">A completion cannot be changed. If it is wrong, withdraw the verification and record another.</p>
            <FormActions>
              <Button type="submit" disabled={saving.isLoading}>
                Save
              </Button>
              <Link to={back} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

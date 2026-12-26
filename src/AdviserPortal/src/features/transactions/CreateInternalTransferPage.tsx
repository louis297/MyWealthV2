import { useState } from "react";
import { useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, Page, PageHeading, Section, TextField } from "@/components/portal";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { type Account, useGetAccountQuery, useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { useGetCustomerQuery, useGetCustomersQuery } from "@/features/customers/customersApi";
import { useCreateInternalTransferMutation } from "@/features/transactions/transactionsApi";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";
import { WithdrawableCash } from "@/features/accounts/WithdrawableCash";
import { anotherCustomer, bookedWhenPosted, differentCustodyMode, isCustodial } from "@/features/accounts/custodyRules";
import { toUtcIso } from "@/shared/time/instant";
import { BookedAtInput } from "@/features/periodClose/BookedAtInput";
import { bookedAtRefusal, splitBookedAtErrors } from "@/features/periodClose/closedPeriod";
import { useClosedThrough } from "@/features/periodClose/useClosedThrough";
import { CustomersOnly } from "@/features/managedFunds/fundOfRecord";
import { cn } from "cn";

type ChosenCustomer = { id: string; name: string };

/** Client-side eligibility of a destination Account (internal-transfers §9). */
function ineligibleReason(candidate: Account, source: Account): string | null {
  if (candidate.id === source.id) {
    return "Source account";
  }
  if (candidate.status !== "Open") {
    return "Closed";
  }
  if (candidate.currency !== source.currency) {
    return "Different currency";
  }
  if (candidate.custodyMode !== source.custodyMode) {
    return differentCustodyMode;
  }
  if (isCustodial(source) && candidate.customerId !== source.customerId) {
    return anotherCustomer;
  }
  return null;
}

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

function problemMessages(error: unknown): string[] {
  if (isNotFound(error)) {
    return ["Not found"];
  }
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

export function CreateInternalTransferPage() {
  const { id: sourceId } = useParams();
  const navigate = useNavigate();
  const [idempotencyKey] = useState(() => crypto.randomUUID());
  const source = useGetAccountQuery(sourceId ?? "", { skip: !sourceId });
  const sourceCustomer = useGetCustomerQuery(source.data?.customerId ?? "", { skip: !source.data?.customerId });
  const [chosenCustomer, setChosenCustomer] = useState<ChosenCustomer | null>(null);
  const [searchInput, setSearchInput] = useState("");
  const search = useDebouncedValue(searchInput.trim(), 300);
  const customers = useGetCustomersQuery({ search, enabledOnly: true }, { skip: search === "" });
  const destinationCustomerId = chosenCustomer?.id ?? source.data?.customerId ?? undefined;
  const destinationCustomerName = chosenCustomer?.name ?? sourceCustomer.data?.name;
  const accounts = useGetAccountsQuery(
    { customerId: destinationCustomerId, pageSize: 100 },
    { skip: !destinationCustomerId },
  );
  const [toAccountId, setToAccountId] = useState("");
  const [amount, setAmount] = useState("");
  const [bookedAt, setBookedAt] = useState("");
  const [bookedAtErrors, setBookedAtErrors] = useState<string[]>([]);
  // adviser-portal-period-close CL10, CL15: the form reads the Tenant item again when it opens.
  const closedPeriod = useClosedThrough(true);
  const [memo, setMemo] = useState("");
  const [reference, setReference] = useState("");
  const [reviewing, setReviewing] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);
  const [createInternalTransfer, { isLoading }] = useCreateInternalTransferMutation();

  if (source.isError) {
    return (
      <Page className="max-w-lg">
        <PageHeading title="Transfer" />
        <Messages messages={problemMessages(source.error)} />
      </Page>
    );
  }
  if (!source.data) {
    return (
      <Page className="max-w-lg">
        <PageHeading title="Transfer" />
        <Muted>Loading…</Muted>
      </Page>
    );
  }

  const from = source.data;
  if (from.customerId === null) {
    return <CustomersOnly />;
  }
  const custodial = isCustodial(from);
  const candidates = accounts.data?.items ?? [];
  const destination = candidates.find((item) => item.id === toAccountId && ineligibleReason(item, from) === null);
  const crossCustomer = destinationCustomerId !== from.customerId;
  const amountValue = Number(amount);

  function chooseCustomer(next: ChosenCustomer) {
    setChosenCustomer(next);
    setSearchInput("");
    setToAccountId("");
    setReviewing(false);
  }

  function onReview() {
    const problems: string[] = [];
    if (!destination) {
      problems.push("Choose a destination account.");
    }
    if (!(Number.isFinite(amountValue) && amountValue > 0)) {
      problems.push("Amount must be greater than 0.");
    }
    if (!custodial && !bookedAt) {
      problems.push("Booked at is required.");
    }
    // CL11: a "Booked at" in the closed period is refused at the input and no request is sent.
    const refused = custodial ? null : bookedAtRefusal(bookedAt, closedPeriod.closedThrough);
    setBookedAtErrors(refused ? [refused] : []);
    setMessages(problems);
    setReviewing(problems.length === 0 && !refused);
  }

  async function onConfirm() {
    if (!destination) {
      return;
    }
    try {
      await createInternalTransfer({
        idempotencyKey,
        body: {
          fromAccountId: from.id,
          toAccountId: destination.id,
          amount: amountValue,
          ...(custodial ? {} : { bookedAt: toUtcIso(bookedAt) }),
          memo: memo.trim() || null,
          reference: reference.trim() || null,
        },
      }).unwrap();
      navigate(`/accounts/${from.id}`);
    } catch (caught: unknown) {
      setReviewing(false);
      // CL11: a 400 under `errors.BookedAt` is shown at the input, and the Tenant item is read again for the hint.
      const { error, bookedAt: bookedAtProblems } = splitBookedAtErrors(caught);
      setBookedAtErrors(bookedAtProblems);
      if (bookedAtProblems.length > 0) {
        closedPeriod.refetch();
      }
      const problems = problemMessages(error);
      setMessages(
        problems.length > 0 || bookedAtProblems.length > 0 ? problems : ["Transfer failed. Check the details and try again."],
      );
    }
  }

  return (
    <Page className="max-w-lg">
      <PageHeading title="Transfer" description={`From ${from.name} (${sourceCustomer.data?.name ?? "…"})`} />
      <Messages messages={messages} />
      <Section title="Destination">
        <Card>
          <CardContent className="flex flex-col gap-4">
            <p className="text-sm">{`Destination customer: ${destinationCustomerName ?? "…"}`}</p>
            <TextField
              id="transfer-customer-search"
              width="long"
              label="Search customers"
              value={searchInput}
              onChange={(event) => setSearchInput(event.target.value)}
              autoComplete="off"
            />
            {search !== "" ? (
              <div className="flex flex-wrap gap-2" aria-label="Customer results">
                {(customers.data?.items ?? []).map((item) => (
                  <Button
                    key={item.id}
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => chooseCustomer({ id: item.id, name: item.name })}
                  >
                    {item.name}
                  </Button>
                ))}
                {customers.data && customers.data.items.length === 0 ? <Muted>No customers found.</Muted> : null}
              </div>
            ) : null}
            <div role="radiogroup" aria-label="Destination account" className="flex flex-col gap-2">
              {candidates.length === 0 ? <Muted>No accounts.</Muted> : null}
              {candidates.map((item) => {
                const reason = ineligibleReason(item, from);
                return (
                  <label
                    key={item.id}
                    className={cn("flex items-center gap-2 text-sm", reason ? "text-muted-foreground opacity-60" : null)}
                  >
                    <input
                      type="radio"
                      name="transfer-destination"
                      value={item.id}
                      disabled={reason !== null}
                      checked={toAccountId === item.id}
                      onChange={() => {
                        setToAccountId(item.id);
                        setReviewing(false);
                      }}
                    />
                    <span>{item.name}</span>
                    <span>{item.currency}</span>
                    {reason ? <span>({reason})</span> : null}
                  </label>
                );
              })}
            </div>
          </CardContent>
        </Card>
      </Section>
      <Section title="Details">
        <Card>
          <CardContent className="flex flex-col gap-4">
            <TextField
              id="transfer-amount"
              label="Amount"
              inputMode="decimal"
              value={amount}
              onChange={(event) => {
                setAmount(event.target.value);
                setReviewing(false);
              }}
            />
            {/* D75: unsettled sale proceeds cannot leave a Custodial account (orders R45). */}
            {custodial ? <WithdrawableCash account={from} /> : null}
            {custodial ? (
              <Muted>{bookedWhenPosted}</Muted>
            ) : (
              <BookedAtInput
                id="transfer-booked-at"
                value={bookedAt}
                onChange={(event) => {
                  setBookedAt(event.target.value);
                  setReviewing(false);
                }}
                closedThrough={closedPeriod.closedThrough}
                errors={bookedAtErrors}
              />
            )}
            <TextField
              id="transfer-memo"
              width="full"
              label="Memo"
              value={memo}
              onChange={(event) => setMemo(event.target.value)}
              maxLength={200}
            />
            <TextField
              id="transfer-reference"
              width="long"
              label="Reference"
              value={reference}
              onChange={(event) => setReference(event.target.value)}
              maxLength={100}
            />
            {reviewing && destination ? (
              <div className="flex flex-col gap-3">
                <p className="text-sm font-medium">
                  {`Transfer ${amountValue.toFixed(2)} ${from.currency} from ${from.name} (${sourceCustomer.data?.name ?? "…"}) to ${destination.name} (${destinationCustomerName ?? "…"})`}
                </p>
                {crossCustomer ? (
                  <Alert>
                    <AlertDescription>
                      The two accounts belong to different customers. Check the destination before you confirm.
                    </AlertDescription>
                  </Alert>
                ) : null}
                <FormActions>
                  <Button type="button" disabled={isLoading} onClick={() => void onConfirm()}>
                    Confirm transfer
                  </Button>
                  <Button type="button" variant="outline" onClick={() => setReviewing(false)}>
                    Edit
                  </Button>
                </FormActions>
              </div>
            ) : (
              <FormActions>
                <Button type="button" onClick={onReview}>
                  Review transfer
                </Button>
              </FormActions>
            )}
          </CardContent>
        </Card>
      </Section>
    </Page>
  );
}

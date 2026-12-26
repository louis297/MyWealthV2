import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { text } from "@/features/dueDiligence/formFields";
import { isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import {
  type ExpenseBody,
  type FundExpense,
  useChangeFundExpenseMutation,
  useEnterFundExpenseMutation,
  useGetFundExpenseQuery,
} from "@/features/fundCharges/fundChargesApi";
import { FormPart, numberOf } from "@/features/managedFunds/formParts";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { cn } from "cn";

function ExpenseForm({ expense, back, send }: { expense?: FundExpense; back: string; send: (body: ExpenseBody) => Promise<void> }) {
  const { fund } = useFundPage();
  const [values, setValues] = useState({
    name: expense?.name ?? "",
    amount: expense ? String(expense.amount) : "",
    from: expense?.from ?? "",
    to: expense?.to ?? "",
    memo: expense?.memo ?? "",
  });
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);
  const set = (name: keyof typeof values) => (event: { target: { value: string } }) => {
    const { value } = event.target;
    setValues((current) => ({ ...current, [name]: value }));
  };

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      await send({
        name: values.name.trim(), amount: numberOf(values.amount), from: text(values.from), to: text(values.to), memo: text(values.memo),
      });
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["Name", "Amount", "From", "To", "Memo"]));
    }
    setBusy(false);
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <FormPart messages={problems.fields.Name} hints={["What the cost is for."]}>
            <TextField id="expense-name" width="long" label="Name" maxLength={200} value={values.name} onChange={set("name")} />
          </FormPart>
          <FormPart messages={problems.fields.Amount}>
            <TextField
              id="expense-amount" width="short" label={`Amount (${fund.baseCurrency})`} inputMode="decimal" value={values.amount}
              onChange={set("amount")}
            />
          </FormPart>
          <FormPart messages={problems.fields.From} hints={["A day after today."]}>
            <TextField id="expense-from" width="short" type="date" label="From" value={values.from} onChange={set("from")} />
          </FormPart>
          <FormPart messages={problems.fields.To} hints={["At most 366 days from the first day to the last."]}>
            <TextField id="expense-to" width="short" type="date" label="To" value={values.to} onChange={set("to")} />
          </FormPart>
          <FormPart messages={problems.fields.Memo}>
            <Field width="full">
              <FieldLabel htmlFor="expense-memo">Memo (optional)</FieldLabel>
              <Textarea id="expense-memo" maxLength={500} value={values.memo} onChange={set("memo")} />
            </Field>
          </FormPart>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={back} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

function NewExpense() {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const [enter] = useEnterFundExpenseMutation();

  async function send(body: ExpenseBody) {
    const { id } = await enter({ fundId: fund.id, body }).unwrap();
    void navigate(`${base}/charges/expenses/${id}`);
  }

  return (
    <Section title="New expense">
      <ExpenseForm back={`${base}/charges`} send={send} />
    </Section>
  );
}

function EditExpense({ expenseId }: { expenseId: string }) {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const { data: expense, isError, refetch } = useGetFundExpenseQuery({ fundId: fund.id, expenseId });
  const [change] = useChangeFundExpenseMutation();
  // Another person changed the expense since it was read: the sentence stands over the expense as read again.
  const [changed, setChanged] = useState(false);
  const record = `${base}/charges/expenses/${expenseId}`;

  async function send(current: FundExpense, body: ExpenseBody) {
    setChanged(false);
    try {
      await change({ fundId: fund.id, expenseId, body: { ...body, rowVersion: current.rowVersion } }).unwrap();
      void navigate(record);
    } catch (error: unknown) {
      if (!isConflict(error)) {
        throw error;
      }
      setChanged(true);
      void refetch();
    }
  }

  if (!expense) {
    return <Muted>{isError ? "This expense could not be read." : "Loading…"}</Muted>;
  }
  if (expense.status !== "Proposed") {
    return <Navigate to={record} replace />;
  }
  return (
    <Section title={`Edit ${expense.name}`}>
      <Messages messages={changed ? ["Another person changed this expense. It is below as it is now."] : []} />
      <ExpenseForm key={expense.rowVersion} expense={expense} back={record} send={(body) => send(expense, body)} />
    </Section>
  );
}

/** adviser-portal-fund-charges: the form of an expense, new or not yet approved (FC6). */
export function FundExpenseFormPage() {
  const { expenseId } = useParams();
  const { base, mayChange } = useFundPage();
  if (!mayChange) {
    return <Navigate to={`${base}/charges`} replace />;
  }
  return expenseId ? <EditExpense expenseId={expenseId} /> : <NewExpense />;
}

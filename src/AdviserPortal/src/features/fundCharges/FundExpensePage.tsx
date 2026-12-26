import { type ReactNode, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound } from "@/features/dueDiligence/problems";
import {
  type FundExpense,
  useApproveFundExpenseMutation,
  useGetFundExpenseQuery,
  usePayFundExpenseMutation,
  useRemoveFundExpenseMutation,
  useStopFundExpenseMutation,
} from "@/features/fundCharges/fundChargesApi";
import { FundChargePaymentTable } from "@/features/fundCharges/FundChargePayments";
import { accruedText, expenseDays } from "@/features/fundCharges/fundChargeText";
import { FundExpenseStatus } from "@/features/fundCharges/FundExpenseStatus";
import { type DialogField, FundDialog } from "@/features/managedFunds/FundDialog";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

type Action = {
  name: string;
  title: string;
  sentences: string[];
  fields?: DialogField[];
  children?: ReactNode;
  send: (values: Record<string, string>) => Promise<unknown>;
};

/** What the person may do with the expense now (FC8 to FC10). */
function useActions(expense: FundExpense): Action[] {
  const me = useAppSelector((state) => state.session.currentUser?.id);
  const { fund, base } = useFundPage();
  const { money } = useMoney();
  const navigate = useNavigate();
  const [remove] = useRemoveFundExpenseMutation();
  const [approve] = useApproveFundExpenseMutation();
  const [stop] = useStopFundExpenseMutation();
  const [pay] = usePayFundExpenseMutation();
  const { rowVersion } = expense;
  const ids = { fundId: fund.id, expenseId: expense.id };
  const isProposed = expense.status === "Proposed";
  const isApproved = expense.status === "Approved";

  const actions: (Action | false)[] = [
    isProposed && {
      name: "Remove",
      title: `Remove ${expense.name}?`,
      sentences: ["It is not approved, so the fund was charged nothing for it."],
      send: async () => {
        await remove(ids).unwrap();
        void navigate(`${base}/charges`);
      },
    },
    isProposed && expense.enteredBy.id !== me && {
      name: "Approve",
      title: "Approve this expense?",
      sentences: [
        `From ${expense.from} the fund is charged ${accruedText(expense.dailyAmount)} a day. An approved expense cannot be changed, only stopped.`,
      ],
      children: (
        <DetailGrid>
          <DetailItem label="Name">{expense.name}</DetailItem>
          <DetailItem label="Amount">{money(expense.amount, expense.currency)}</DetailItem>
          <DetailItem label="Days">{expenseDays(expense)}</DetailItem>
          <DetailItem label="A day">{`${accruedText(expense.dailyAmount)} ${expense.currency}`}</DetailItem>
        </DetailGrid>
      ),
      send: () => approve({ ...ids, rowVersion }).unwrap(),
    },
    isApproved && expense.lastDay >= utcDate() && {
      name: "Stop",
      title: `Stop ${expense.name}?`,
      sentences: ["The expense accrues through that day and no longer. What has accrued stays."],
      fields: [
        { name: "LastDay", label: "Last day", kind: "date", missing: "Enter the last day." },
        { name: "Reason", label: "Reason", kind: "text", missing: "Enter a reason.", maxLength: 500 },
      ],
      send: ({ LastDay, Reason }) => stop({ ...ids, body: { lastDay: LastDay, reason: Reason, rowVersion } }).unwrap(),
    },
    isApproved && expense.payableAmount > 0 && {
      name: "Pay what has accrued",
      title: "Pay what has accrued?",
      sentences: [
        `${money(expense.payableAmount, expense.currency)} is paid from the fund's bank account to the firm's bank account: what has accrued through ${fund.valuedThrough}, less what was paid.`,
      ],
      send: async () => {
        const { id } = await pay(ids).unwrap();
        void navigate(`${base}/charges/payments/${id}`);
      },
    },
  ];
  return actions.filter((action) => action !== false);
}

function Actions({ expense, onConflict }: { expense: FundExpense; onConflict: () => void }) {
  const { base } = useFundPage();
  const actions = useActions(expense);
  const [asked, setAsked] = useState<Action | null>(null);
  return (
    <div className="flex flex-wrap gap-2">
      {expense.status === "Proposed" ? (
        <Link to={`${base}/charges/expenses/${expense.id}/edit`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>Edit</Link>
      ) : null}
      {actions.map((action) => (
        <Button key={action.name} type="button" size="sm" variant="outline" onClick={() => setAsked(action)}>{action.name}</Button>
      ))}
      {asked ? (
        <FundDialog
          title={asked.title}
          sentences={asked.sentences}
          fields={asked.fields}
          action={asked.name}
          send={asked.send}
          onConflict={onConflict}
          onClose={() => setAsked(null)}
        >
          {asked.children}
        </FundDialog>
      ) : null}
    </div>
  );
}

function Grid({ expense }: { expense: FundExpense }) {
  const { money } = useMoney();
  const { currency, stopped } = expense;
  return (
    <Card>
      <CardContent className="flex flex-col gap-4">
        <DetailGrid>
          <DetailItem label="Amount">{money(expense.amount, currency)}</DetailItem>
          <DetailItem label="Days">{expenseDays(expense)}</DetailItem>
          <DetailItem label="A day">
            {`${accruedText(expense.dailyAmount)} ${currency}`}
            <span className="block text-xs text-muted-foreground">{`The amount over ${expense.days} days`}</span>
          </DetailItem>
          <DetailItem label="Accrued">{`${accruedText(expense.accruedAmount)} ${currency}`}</DetailItem>
          <DetailItem label="Paid">{money(expense.paidAmount, currency)}</DetailItem>
          <DetailItem label="To pay now">{money(expense.payableAmount, currency)}</DetailItem>
          {expense.memo ? <DetailItem label="Memo">{expense.memo}</DetailItem> : null}
        </DetailGrid>
        <div className="flex flex-col gap-1 text-sm">
          <p>{`Entered by ${expense.enteredBy.name}, ${formatInstant(expense.enteredAt)}`}</p>
          {expense.approvedBy && expense.approvedAt ? (
            <p>{`Approved by ${expense.approvedBy.name}, ${formatInstant(expense.approvedAt)}`}</p>
          ) : null}
          {stopped ? (
            <p>{`Stopped after ${stopped.lastDay} by ${stopped.by.name}, ${formatInstant(stopped.at)}: ${stopped.reason}`}</p>
          ) : null}
        </div>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-charges "The page of an expense" (FC7 to FC10). */
export function FundExpensePage() {
  const { expenseId = "" } = useParams();
  const { fund, base, mayChange } = useFundPage();
  const me = useAppSelector((state) => state.session.currentUser?.id);
  const { data: expense, error, refetch } = useGetFundExpenseQuery({ fundId: fund.id, expenseId });
  const [messages, setMessages] = useState<string[]>([]);
  const all = <Link to={`${base}/charges`} className={recordLinkClass}>All charges</Link>;

  if (isNotFound(error)) {
    return (
      <Section title="Expense">
        <Muted>This fund has no such expense.</Muted>
        <p className="text-sm">{all}</p>
      </Section>
    );
  }
  if (!expense) {
    return <Muted>{error ? "The expense could not be read." : "Loading…"}</Muted>;
  }

  return (
    <div className="flex flex-col gap-6">
      <Section
        title={
          <span className="flex flex-wrap items-center gap-2">
            {expense.name}
            <span className="text-sm font-normal text-muted-foreground"><FundExpenseStatus expense={expense} /></span>
          </span>
        }
      >
        <Messages messages={messages} />
        <Grid expense={expense} />
        {mayChange && expense.status === "Proposed" && expense.enteredBy.id === me ? (
          <Muted>A second person approves an expense you entered.</Muted>
        ) : null}
        {mayChange ? (
          <Actions
            expense={expense}
            onConflict={() => {
              setMessages(["Another person changed this expense. It is shown as it is now."]);
              void refetch();
            }}
          />
        ) : null}
        <p className="flex flex-wrap gap-4 text-sm">
          <Link to={`${base}/charges/accruals?fundExpenseId=${expense.id}`} className={recordLinkClass}>Its accruals</Link>
          {all}
        </p>
      </Section>
      <Section title="Payments">
        <FundChargePaymentTable fundExpenseId={expense.id} none="No payment." />
      </Section>
    </div>
  );
}

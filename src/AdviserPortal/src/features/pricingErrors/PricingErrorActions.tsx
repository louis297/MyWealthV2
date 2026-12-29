import { type ReactNode, useState } from "react";
import { Link, useNavigate } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Muted } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { text } from "@/features/dueDiligence/formFields";
import { type DialogField, FundDialog } from "@/features/managedFunds/FundDialog";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import {
  type PricingError,
  type PricingErrorStep,
  useDeletePricingErrorMutation,
  useTakePricingErrorStepMutation,
  useWritePricingErrorFollowUpMutation,
} from "@/features/pricingErrors/pricingErrorsApi";
import { differenceText, outcomeWords } from "@/features/pricingErrors/pricingErrorText";
import { cn } from "cn";

type Action = {
  name: string;
  title?: string;
  sentences: string[];
  fields?: DialogField[];
  children?: ReactNode;
  note?: string;
  send: (values: Record<string, string>) => Promise<unknown>;
};

/** What the second person approves, once more (PE16). */
function WhatIsApproved({ error }: { error: PricingError }) {
  const { money } = useMoney();
  const { proposal, currency } = error;
  return proposal ? (
    <DetailGrid>
      <DetailItem label="Outcome">{outcomeWords[proposal.outcome] ?? proposal.outcome}</DetailItem>
      <DetailItem label="Reason">{proposal.reason}</DetailItem>
      <DetailItem label="Largest difference">{differenceText(error.largestErrorPercent)}</DetailItem>
      <DetailItem label="Owed to those who got too little">{money(error.totals.compensation, currency)}</DetailItem>
      <DetailItem label="The firm's payment">{money(error.firmPayment.amount, currency)}</DetailItem>
    </DetailGrid>
  ) : null;
}

/** PE14 to PE17: the steps that the server allows now. "Approve" is a second person's. */
function useActions(error: PricingError): Action[] {
  const { fund, base } = useFundPage();
  const me = useAppSelector((state) => state.session.currentUser?.id);
  const navigate = useNavigate();
  const [remove] = useDeletePricingErrorMutation();
  const [take] = useTakePricingErrorStepMutation();
  const { rowVersion, proposal, allowed } = error;
  const ids = { fundId: fund.id, errorId: error.id };
  const step = (taken: PricingErrorStep) => take({ ...ids, step: taken }).unwrap();

  const actions: (Action | false)[] = [
    allowed.includes("Delete") && {
      name: "Delete",
      title: "Delete this draft?",
      sentences: ["Its days, deals and lines go with it."],
      send: async () => {
        await remove(ids).unwrap();
        void navigate(`${base}/pricing-errors`);
      },
    },
    allowed.includes("Propose") && {
      name: "Propose the outcome",
      sentences: [],
      fields: [
        {
          name: "Outcome",
          label: "Outcome",
          kind: "choice",
          missing: "Choose an outcome.",
          options: [
            {
              value: "Material",
              label: "Material: the accounts that got too little are compensated, and each is given a notice",
              refused: error.noticeText === null && "Write what the notice tells a unit holder before the error is proposed as material.",
            },
            { value: "NotMaterial", label: "Not material: nobody is compensated and no notice is made" },
          ],
        },
        { name: "Reason", label: "Reason", kind: "text", missing: "Enter a reason.", maxLength: 500 },
      ],
      note:
        "Another TenantAdmin must approve the outcome. The platform shows the size of each day beside the threshold of the fund; what that means is for your firm to say.",
      send: ({ Outcome, Reason }) => step({ action: "propose", body: { outcome: Outcome, reason: Reason, rowVersion } }),
    },
    allowed.includes("Withdraw") && {
      name: "Withdraw the proposal",
      title: "Withdraw the proposal?",
      sentences: ["The error becomes a draft again and the proposal is dropped."],
      send: () => step({ action: "withdraw", body: { rowVersion } }),
    },
    allowed.includes("Approve") && proposal !== null && proposal.proposedBy.id !== me && {
      name: "Approve",
      title: "Approve this outcome?",
      sentences: [],
      children: <WhatIsApproved error={error} />,
      note:
        proposal.outcome === "Material"
          ? "The next valuation run applies it: units are issued, money is credited, and a notice is made for each account that got too little. It cannot be undone."
          : "Nobody is compensated and no notice is made. The record stays, and its figures never change.",
      send: () => step({ action: "approve", body: { rowVersion } }),
    },
  ];
  return actions.filter((action) => action !== false);
}

type StepProps = { error: PricingError; onAsk: () => void; onConflict: () => void };

/** The actions on a pricing error, for a TenantAdmin of an Open fund. */
export function ErrorActions({ error, onAsk, onConflict }: StepProps) {
  const { base } = useFundPage();
  const me = useAppSelector((state) => state.session.currentUser?.id);
  const actions = useActions(error);
  const [asked, setAsked] = useState<Action | null>(null);
  const isChangeable = error.allowed.includes("Change");
  return (
    <>
      {error.allowed.includes("Approve") && error.proposal?.proposedBy.id === me ? (
        <Muted>A second person approves an outcome you proposed.</Muted>
      ) : null}
      {isChangeable || actions.length > 0 ? (
        <div className="flex flex-wrap gap-2">
          {isChangeable ? (
            <Link to={`${base}/pricing-errors/${error.id}/edit`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>Edit</Link>
          ) : null}
          {actions.map((action) => (
            <Button
              key={action.name} type="button" size="sm" variant="outline"
              onClick={() => {
                onAsk();
                setAsked(action);
              }}
            >
              {action.name}
            </Button>
          ))}
        </div>
      ) : null}
      {asked ? (
        <FundDialog
          title={asked.title ?? asked.name}
          sentences={asked.sentences}
          fields={asked.fields}
          note={asked.note}
          action={asked.name}
          send={asked.send}
          onConflict={onConflict}
          onClose={() => setAsked(null)}
        >
          {asked.children}
        </FundDialog>
      ) : null}
    </>
  );
}

/** PE18: the follow-up is written in every status, and on a Closed fund too. */
export function FollowUpAction({ error, onAsk, onConflict }: StepProps) {
  const { fund } = useFundPage();
  const [write] = useWritePricingErrorFollowUpMutation();
  const [asking, setAsking] = useState(false);
  return (
    <>
      <Button
        type="button" size="sm" variant="outline"
        onClick={() => {
          onAsk();
          setAsking(true);
        }}
      >
        Write the follow-up
      </Button>
      {asking ? (
        <FundDialog
          title="Write the follow-up"
          sentences={[]}
          fields={[
            { name: "CorrectedOn", label: "Cause put right on (optional)", kind: "date", start: error.correctedOn ?? "" },
            {
              name: "PreventionSteps", label: "What was done so that it does not happen again (optional)", kind: "text", maxLength: 2000,
              start: error.preventionSteps ?? "",
            },
          ]}
          action="Save"
          send={({ CorrectedOn, PreventionSteps }) =>
            write({
              fundId: fund.id,
              errorId: error.id,
              body: { correctedOn: text(CorrectedOn), preventionSteps: text(PreventionSteps), rowVersion: error.rowVersion },
            }).unwrap()}
          onConflict={onConflict}
          onClose={() => setAsking(false)}
        />
      ) : null}
    </>
  );
}

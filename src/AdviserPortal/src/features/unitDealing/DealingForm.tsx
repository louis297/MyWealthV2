import { type FormEvent, type ReactNode, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { useAccountPage } from "@/features/accounts/AccountDetailPage";
import type { CustomerAccount } from "@/features/accounts/accountsApi";
import { isCustodial } from "@/features/accounts/custodyRules";
import { text } from "@/features/dueDiligence/formFields";
import { noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { notAvailable, useReleasedDownload } from "@/features/fundUpdates/releasedFundUpdate";
import { FormPart } from "@/features/managedFunds/formParts";
import { formatUnitPrice, waitsClass } from "@/features/managedFunds/fundText";
import {
  type DealingFund,
  type DealingInstructionBody,
  useEnterDealingInstructionMutation,
  useGetDealingFundsQuery,
} from "@/features/unitDealing/unitDealingApi";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** What the two forms have in common, and how they differ in words. */
type FormWords = { title: string; noFund: (currency: string) => string; action: string; one: string; stays: string; reserved: string };

/** What a form sends of its own, or the messages of the fields it refuses before it sends. */
export type Asked = { body: Pick<DealingInstructionBody, "kind" | "amount" | "form" | "units"> } | { refused: Record<string, string[]> };

/** adviser-portal-fund-update UP35: the latest released fund update of the fund, as a download, and the page of all of them. */
function LatestFundUpdate({ fund, quarterEnd }: { fund: DealingFund; quarterEnd: string }) {
  const { refused, download } = useReleasedDownload();
  return (
    <div className="flex flex-wrap items-baseline gap-x-4 gap-y-1">
      <button type="button" className={`${recordLinkClass} text-left`} onClick={() => void download(fund, quarterEnd)}>
        {`Fund update of the quarter to ${quarterEnd}`}
      </button>
      <Link to={`/fund-updates/${fund.managedFundId}`} className={recordLinkClass}>All fund updates</Link>
      {refused ? <span>{notAvailable}</span> : null}
    </div>
  );
}

/** adviser-portal-fund-dealing UD5, UD9: what an instruction entered now would get of the fund. */
function AboutTheFund({ fund, words, children }: { fund: DealingFund; words: FormWords; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-1 text-sm">
      <p>
        {fund.lastPrice
          ? `Last published price: ${formatUnitPrice(fund.lastPrice.price, fund.priceDecimals)} ${fund.baseCurrency} for ${fund.lastPrice.date}`
          : "No price is published yet. The launch price applies while no unit is on issue."}
      </p>
      <p>{`${words.one} entered now gets the price of ${fund.nextPricingDay}. It can be cancelled until ${formatInstant(fund.nextCutOffAt)}.`}</p>
      {children}
      {fund.heldDate ? (
        <p className={waitsClass}>{`The price of ${fund.heldDate} of this fund is held. ${words.one} waits until it is settled, and ${words.stays}.`}</p>
      ) : null}
      {fund.latestFundUpdate ? <LatestFundUpdate key={fund.managedFundId} fund={fund} quarterEnd={fund.latestFundUpdate} /> : null}
    </div>
  );
}

/**
 * The frame of the form of an application and of a redemption, under the header of the account: the fund, what is known of it,
 * the fields of the form, the memo and the button. The Idempotency-Key is made when the form opens and kept until it is left.
 */
export function DealingForm({
  words,
  choose,
  about,
  fields,
  ask,
}: {
  words: FormWords;
  /** The funds of the read that the form offers. */
  choose: (fund: DealingFund, account: CustomerAccount) => boolean;
  about: (fund: DealingFund) => ReactNode;
  fields: (fund: DealingFund | null, messages: Record<string, string[]>) => ReactNode;
  ask: (fund: DealingFund) => Asked;
}) {
  const { account, closing } = useAccountPage();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const mayDeal = account.customerId !== null && isCustodial(account) && account.status === "Open" && !closing;
  // The pricing day and the cut-off of the next instruction change with the time, so the read is of now.
  const { data, isError } = useGetDealingFundsQuery(undefined, { skip: !mayDeal, refetchOnMountOrArgChange: true });
  const [enter, { isLoading }] = useEnterDealingInstructionMutation();
  const [idempotencyKey] = useState(() => crypto.randomUUID());
  const [chosen, setChosen] = useState<string | null>(null);
  const [memo, setMemo] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);

  if (!mayDeal || account.customerId === null) {
    return <Muted>Units are applied for and redeemed on an Open Custodial account of a customer.</Muted>;
  }
  if (!data) {
    return <Muted>{isError ? "The managed funds could not be read." : "Loading…"}</Muted>;
  }
  const funds = data.items.filter((item) => choose(item, account));
  if (funds.length === 0) {
    return <Muted>{words.noFund(account.currency)}</Muted>;
  }

  const wanted = chosen ?? params.get("fund");
  const fund = funds.find((item) => item.managedFundId === wanted) ?? (funds.length === 1 ? funds[0] : null);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!fund) {
      setProblems({ fields: { ManagedFundId: ["Choose a fund."] }, general: [] });
      return;
    }
    const asked = ask(fund);
    if ("refused" in asked) {
      setProblems({ fields: asked.refused, general: [] });
      return;
    }
    setProblems(noProblems);
    try {
      const created = await enter({
        body: { ...asked.body, managedFundId: fund.managedFundId, accountId: account.id, memo: text(memo) },
        idempotencyKey,
      }).unwrap();
      void navigate(`/dealing-instructions/${created.id}`);
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["ManagedFundId", "Amount", "Units", "Memo"]));
    }
  }

  return (
    <Section title={words.title}>
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <FormPart messages={problems.fields.ManagedFundId}>
              <SelectField id="dealing-fund" width="long" label="Fund" value={fund?.managedFundId ?? ""} onChange={(event) => setChosen(event.target.value)}>
                {funds.map((item) => <SelectItem key={item.managedFundId} value={item.managedFundId}>{item.name}</SelectItem>)}
              </SelectField>
            </FormPart>
            {fund ? <AboutTheFund fund={fund} words={words}>{about(fund)}</AboutTheFund> : null}
            {fields(fund, problems.fields)}
            <FormPart messages={problems.fields.Memo} hints={["An internal note. The customer does not read it."]}>
              <TextField id="dealing-memo" width="long" label="Memo (optional)" maxLength={500} value={memo} onChange={(event) => setMemo(event.target.value)} />
            </FormPart>
            <Muted>{words.reserved}</Muted>
            <Messages messages={problems.general} />
            <FormActions>
              <Button type="submit" disabled={isLoading}>{words.action}</Button>
              <Link to={`/accounts/${account.id}/holdings`} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

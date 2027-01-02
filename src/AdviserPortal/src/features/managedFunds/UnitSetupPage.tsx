import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { FormPart, numberOf, numberProblems } from "@/features/managedFunds/formParts";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { useSetUpFundUnitMutation } from "@/features/managedFunds/managedFundsApi";
import { PricingTermsFields, startingTerms, termsDraft, termsFieldNames, termsOf, termsProblems } from "@/features/managedFunds/PricingTermsFields";
import { cn } from "cn";

/** adviser-portal-managed-funds "Set up the units" (FU16). */
export function UnitSetupPage() {
  const { fund, base, readAgain } = useFundPage();
  const navigate = useNavigate();
  const [setUp, { isLoading }] = useSetUpFundUnitMutation();
  const [symbol, setSymbol] = useState("");
  const [launchPrice, setLaunchPrice] = useState("");
  const [terms, setTerms] = useState(() => termsDraft(startingTerms));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const prices = `${base}/unit-prices`;

  if (fund.unit || fund.status !== "Open") {
    return <Navigate to={prices} replace />;
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const refused = { ...numberProblems({ LaunchPrice: launchPrice }), ...termsProblems(terms) };
    setProblems({ fields: refused, general: [] });
    if (Object.keys(refused).length > 0) {
      return;
    }
    try {
      await setUp({
        fundId: fund.id,
        body: { symbol: symbol.trim(), launchPrice: numberOf(launchPrice) as number, ...termsOf(terms), rowVersion: fund.rowVersion },
      }).unwrap();
      void navigate(prices);
    } catch (error: unknown) {
      if (isConflict(error)) {
        setProblems({ fields: {}, general: ["Another person changed this fund. Check it and save again."] });
        readAgain();
        return;
      }
      setProblems(problemsOf(error, ["Symbol", "LaunchPrice", ...termsFieldNames]));
    }
  }

  return (
    <Section title="Set up the units">
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <FormPart messages={problems.fields.Symbol} hints={["The symbol and the launch price cannot be changed later."]}>
              <TextField id="unit-symbol" width="short" label="Symbol" maxLength={32} value={symbol} onChange={(event) => setSymbol(event.target.value)} />
            </FormPart>
            <FormPart messages={problems.fields.LaunchPrice}>
              <TextField id="unit-launch-price" width="short" label="Launch price" inputMode="decimal" value={launchPrice} onChange={(event) => setLaunchPrice(event.target.value)} />
            </FormPart>
            <PricingTermsFields draft={terms} onChange={setTerms} currency={fund.baseCurrency} fields={problems.fields} />
            <Muted>From now on the platform prices the fund for each pricing day and is the only source of that price.</Muted>
            <Messages messages={problems.general} />
            <FormActions>
              <Button type="submit" disabled={isLoading}>Save</Button>
              <Link to={prices} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

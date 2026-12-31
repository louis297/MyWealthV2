import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isConflict, isNotFound, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useChangeFundTaxSettingsMutation, useStateFundTaxSettingsMutation } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { TaxSettingsGrid } from "@/features/fundTax/TaxSettingsGrid";
import { FormPart } from "@/features/managedFunds/formParts";
import { problemCode } from "@/shared/api/problem";
import { cn } from "cn";

/** The codes of a 409 after which nothing of the settings can be written any more (fund-income R5; fund-limits R24). */
const settled = ["fund_tax_settings_in_effect", "fund_tax_settings_ended"];

/** The one field of the form. `send` throws what the server refuses. */
function DayForm({ start, send }: { start: string; send: (day: string | null) => Promise<void> }) {
  const { fund, base } = useFundTaxPage();
  const [from, setFrom] = useState(start);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      await send(from || null);
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["MultiRatePieFrom"]));
    }
    setBusy(false);
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <FormPart
            messages={problems.fields.MultiRatePieFrom}
            hints={[`A day after today (UTC), and not before the start day of the fund, ${fund.startDate}.`]}
          >
            <TextField id="tax-settings-from" width="short" type="date" label="From" value={from} onChange={(event) => setFrom(event.target.value)} />
          </FormPart>
          <Muted>
            From this day the platform works out the income of the fund for every day. The settings cannot be changed or removed once the
            day has come. Whether the fund is a multi-rate PIE is your firm's to settle with its tax adviser: the platform takes the
            statement and checks nothing.
          </Muted>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={base} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

/**
 * adviser-portal-fund-income "The form of the tax settings" (FI15 to FI17), new or for settings that are not in effect yet. A form
 * that has nothing to write opens the tab Overview.
 */
export function FundTaxSettingsFormPage({ edit = false }: { edit?: boolean }) {
  const { fund, settings, base, mayChange, readAgain } = useFundTaxPage();
  const navigate = useNavigate();
  const [state] = useStateFundTaxSettingsMutation();
  const [change] = useChangeFundTaxSettingsMutation();
  // Why the last save was refused, over what is read again: the form, or the settings when they can no longer be written.
  const [refused, setRefused] = useState<{ messages: string[]; settled: boolean } | null>(null);

  async function send(multiRatePieFrom: string | null) {
    setRefused(null);
    try {
      if (edit && settings) {
        await change({ fundId: fund.id, body: { multiRatePieFrom, rowVersion: settings.rowVersion } }).unwrap();
      } else {
        await state({ fundId: fund.id, body: { multiRatePieFrom } }).unwrap();
      }
      void navigate(base);
    } catch (error: unknown) {
      if (settled.includes(problemCode(error) ?? "")) {
        setRefused({ messages: problemsOf(error).general, settled: true });
      } else if (isConflict(error)) {
        setRefused({ messages: ["Another person changed these settings. They are below as they are now."], settled: false });
      } else if (edit && isNotFound(error)) {
        void navigate(base);
      } else {
        throw error;
      }
      readAgain();
    }
  }

  if (refused?.settled) {
    return (
      <Section title="Tax settings">
        <Messages messages={refused.messages} />
        {settings ? <TaxSettingsGrid fund={fund} settings={settings} /> : null}
      </Section>
    );
  }
  const writable = edit ? settings?.state === "Pending" : settings === null && fund.baseCurrency === "NZD";
  if (!writable || !mayChange) {
    return <Navigate to={base} replace />;
  }
  return (
    <Section title={edit ? "Change the day of the tax settings" : "State the tax settings"}>
      <Messages messages={refused?.messages ?? []} />
      <DayForm key={settings?.rowVersion} start={settings?.multiRatePieFrom ?? ""} send={send} />
    </Section>
  );
}

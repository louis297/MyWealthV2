import { useState } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { LastPieDaySection } from "@/features/fundLimits/LastPieDaySection";
import { type FundTaxQuarterSummary, useGetFundTaxQuartersQuery, useRemoveFundTaxSettingsMutation } from "@/features/fundTax/fundTaxApi";
import { FundIrdNumber } from "@/features/fundTax/FundIrdNumber";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { quarterName } from "@/features/fundTax/fundTaxText";
import { TaxSettingsGrid } from "@/features/fundTax/TaxSettingsGrid";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { waitsClass } from "@/features/managedFunds/fundText";
import { formatMoney } from "@/shared/format/money";
import { cn } from "cn";

/** FI11. The base currency of a fund cannot be changed, so a fund in another currency never has the form (point 5). */
function NoTaxSettings() {
  const { fund, base, mayChange } = useFundTaxPage();
  return (
    <>
      <Muted>This fund has no tax settings. The platform works out no income for it.</Muted>
      {fund.baseCurrency !== "NZD" ? (
        <Muted>The income of a fund is worked out for a fund in NZD only.</Muted>
      ) : mayChange ? (
        <div>
          <Link to={`${base}/settings/new`} className={cn(buttonVariants({ size: "sm" }))}>State the tax settings</Link>
        </div>
      ) : null}
    </>
  );
}

/** What an open quarter waits for, after its name, and whether that is a person. */
function waitOf({ status, taxPayable, outstanding }: FundTaxQuarterSummary, currency: string): { words: string; isPerson: boolean } {
  if (status === "Held") {
    return { words: " is held: a person releases it.", isPerson: true };
  }
  if (status === "Ready") {
    return { words: " is ready: the next valuation run applies it.", isPerson: false };
  }
  return {
    words: (taxPayable ?? 0) < 0
      ? ": a refund from Inland Revenue is not recorded as received."
      : `: ${formatMoney(outstanding ?? 0, currency, 2)} to pay to Inland Revenue is not recorded as paid.`,
    isPerson: true,
  };
}

/** adviser-portal-fund-tax FT22: the quarters that wait for a person or for the run. */
function OpenQuarters() {
  const { fund, base } = useFundTaxPage();
  const { data, isError } = useGetFundTaxQuartersQuery({ fundId: fund.id, open: true, pageSize: 20 });
  return (
    <Section title="Open quarters">
      {data ? (
        <ul className="flex flex-col gap-1 text-sm">
          {data.items.map((quarter) => {
            const { words, isPerson } = waitOf(quarter, fund.baseCurrency);
            return (
              <li key={quarter.id} className={isPerson ? waitsClass : undefined}>
                <Link to={`${base}/quarters/${quarter.id}`} className={recordLinkClass}>{quarterName(quarter)}</Link>
                {words}
              </li>
            );
          })}
        </ul>
      ) : (
        <Muted>{isError ? "The open quarters could not be read." : "Loading…"}</Muted>
      )}
    </Section>
  );
}

/** adviser-portal-fund-income "The tab Overview" (FI11 to FI14), and what the tax has come to (adviser-portal-fund-tax FT22). */
export function FundTaxOverviewTab() {
  const { fund, settings, base, mayWrite, mayChange, readAgain } = useFundTaxPage();
  const [remove] = useRemoveFundTaxSettingsMutation();
  const [removing, setRemoving] = useState(false);
  const pending = settings?.state === "Pending";

  async function onRemove() {
    try {
      await remove(fund.id).unwrap();
    } catch (error: unknown) {
      // The settings may have come into effect or be gone since they were read.
      readAgain();
      throw error;
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <Section
        title="Tax settings"
        actions={pending && mayChange ? (
          <div className="flex gap-2">
            <Link to={`${base}/settings/edit`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>Change the day</Link>
            <Button type="button" size="sm" variant="outline" onClick={() => setRemoving(true)}>Remove</Button>
          </div>
        ) : null}
      >
        {settings ? <TaxSettingsGrid fund={fund} settings={settings} /> : <NoTaxSettings />}
        {settings?.state === "InEffect" && mayWrite ? <Muted>Settings in effect cannot be changed or removed.</Muted> : null}
      </Section>
      {settings ? <FundIrdNumber settings={settings} /> : null}
      {settings && fund.openFundTaxQuarters > 0 ? <OpenQuarters /> : null}
      {settings ? <LastPieDaySection settings={settings} /> : null}
      {/* Beside the section, since a refusal stays in the dialog when the fund, read again, has no tax settings any more. */}
      {removing ? (
        <FundDialog
          title="Remove the tax settings?"
          sentences={[
            "The fund then has no tax settings, and no income is worked out for it. They can be stated again.",
            ...(settings?.multiRatePieTo ? ["The last PIE day goes with them."] : []),
          ]}
          action="Remove"
          send={onRemove}
          onClose={() => setRemoving(false)}
        />
      ) : null}
    </div>
  );
}

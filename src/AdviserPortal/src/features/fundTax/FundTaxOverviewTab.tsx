import { useState } from "react";
import { Link } from "react-router";
import { Muted, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { useRemoveFundTaxSettingsMutation } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { TaxSettingsGrid } from "@/features/fundTax/TaxSettingsGrid";
import { FundDialog } from "@/features/managedFunds/FundDialog";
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

/** adviser-portal-fund-income "The tab Overview" (FI11 to FI14). */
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
      {/* Beside the section, since a refusal stays in the dialog when the fund, read again, has no tax settings any more. */}
      {removing ? (
        <FundDialog
          title="Remove the tax settings?"
          sentences={["The fund then has no tax settings, and no income is worked out for it. They can be stated again."]}
          action="Remove"
          send={onRemove}
          onClose={() => setRemoving(false)}
        />
      ) : null}
    </div>
  );
}

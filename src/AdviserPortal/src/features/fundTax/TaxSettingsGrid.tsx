import { DetailGrid, DetailItem, Muted } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import type { FundTaxSettings } from "@/features/fundTax/fundTaxApi";
import {
  attributionPeriodWords,
  calculationOptionWords,
  notAttributedYet,
  notValuedYet,
  notWorkedOutYet,
  settingsStateWords,
} from "@/features/fundTax/fundTaxText";
import type { ManagedFund } from "@/features/managedFunds/managedFundsApi";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-fund-income "A fund with tax settings" (FI12): what the firm stated, and how far the platform has worked. */
export function TaxSettingsGrid({ fund, settings }: { fund: ManagedFund; settings: FundTaxSettings }) {
  return (
    <>
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Your firm states that the fund is a multi-rate PIE from">{settings.multiRatePieFrom}</DetailItem>
            <DetailItem label="State">{settingsStateWords[settings.state] ?? settings.state}</DetailItem>
            <DetailItem label="Attribution period">{attributionPeriodWords[settings.attributionPeriod] ?? settings.attributionPeriod}</DetailItem>
            <DetailItem label="Tax is worked out">{calculationOptionWords[settings.calculationOption] ?? settings.calculationOption}</DetailItem>
            <DetailItem label="Income worked out through">{settings.incomeThrough ?? notWorkedOutYet}</DetailItem>
            <DetailItem label="Attributed through">{fund.attributedThrough ?? notAttributedYet}</DetailItem>
            <DetailItem label="Valued through">{fund.valuedThrough ?? notValuedYet}</DetailItem>
            <DetailItem label="Stated by">{`${settings.statedBy.name}, ${formatInstant(settings.statedAt)}`}</DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
      <Muted>
        This is your firm's statement. The platform works out the income of the fund from that day and checks the statement against
        nothing.
      </Muted>
      <Muted>The attribution period and the way the tax is worked out are the same for every fund and cannot be set.</Muted>
      <Muted>The income of a day is worked out two days after it, when the fund valuation of that day is stored.</Muted>
    </>
  );
}

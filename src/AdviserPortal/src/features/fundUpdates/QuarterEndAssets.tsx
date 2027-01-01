import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { FundUpdateFigures } from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { assetTypeWords, mixFrom, noteLines, notStated, riskBasisWords } from "@/features/fundUpdates/fundUpdateText";
import { MixRowsTable } from "@/features/fundUpdates/MixRowsTable";
import { PricingErrorSentences } from "@/features/fundUpdates/PricingErrorSentences";
import { figuresTitle, quarterPercent, TableCard } from "@/features/fundUpdates/QuarterEndReturns";
import { useMoney } from "@/features/managedFunds/fundText";
import { ShareBar } from "@/shared/components/ShareBar";

// adviser-portal-fund-update "The figures" (UP14 to UP16), in the order of the document. Every figure is a field of the read.

const shareText = (percent: number | null) => (percent === null ? "Not available" : quarterPercent(percent));

function Example({ example, currency }: { example: FundUpdateFigures["example"]; currency: string }) {
  const { money, amount } = useMoney();
  const afterTax = example.returnAfterTax === null
    ? "no return after tax is worked out"
    : `a return after tax of ${amount(example.returnAfterTax, currency)}`;
  return (
    <Section title="Example">
      <p className="text-sm">
        {`For ${money(example.amount, currency)} in the fund from ${example.from} to ${example.to}: a return after fund charges of ${amount(example.returnAfterCharges, currency)} (${quarterPercent(example.returnPercent)}), other charges of ${amount(example.otherCharges, currency)}, and ${afterTax}.`}
      </p>
    </Section>
  );
}

function ActualMix({ mix, currency }: { mix: FundUpdateFigures["actualMix"]; currency: string }) {
  const { money } = useMoney();
  return (
    <Section title={figuresTitle("Actual investment mix", mix.complete)}>
      <TableCard>
        <Table aria-label="Actual investment mix">
          <TableHeader>
            <TableRow>
              <TableHead>Asset category</TableHead>
              <TableHead numeric>Value</TableHead>
              <TableHead numeric>Share</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {mix.categories.map(({ category, value, percent }) => (
              <TableRow key={category}>
                <TableCell className="whitespace-normal">{assetTypeWords(category)}</TableCell>
                <TableCell numeric>{money(value, currency)}</TableCell>
                <TableCell numeric>
                  <span className="inline-flex items-center gap-2">
                    {percent === null ? null : <ShareBar fraction={percent / 100} />}
                    <span className="min-w-12">{shareText(percent)}</span>
                  </span>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
          <TableFooter>
            <TableRow>
              <TableCell>Total</TableCell>
              <TableCell numeric>{money(mix.total, currency)}</TableCell>
              <TableCell />
            </TableRow>
          </TableFooter>
        </Table>
      </TableCard>
      <Muted>Each share is rounded by itself, so the shares need not add up to 100.</Muted>
    </Section>
  );
}

function TargetMixOfQuarter({ mix }: { mix: FundUpdateFigures["targetMix"] }) {
  const { base } = useFundUpdatesPage();
  return (
    <Section title="Target investment mix">
      {mix ? (
        <>
          <p className="text-sm">{mixFrom(mix)}</p>
          <MixRowsTable label="Target investment mix" rows={mix.rows} />
        </>
      ) : <Muted>Not stated for this quarter end.</Muted>}
      <p className="text-sm">
        <Link to={`${base}/target-mix`} className={recordLinkClass}>Target mix</Link>
      </p>
    </Section>
  );
}

/** An Instrument with no country recorded is "Not stated"; cash has none to record. */
const countryText = (country: string | null, instrumentId: string | null) => country ?? (instrumentId === null ? "—" : notStated);

function LargestAssets({ assets: { items, totalPercent }, currency }: { assets: FundUpdateFigures["topAssets"]; currency: string }) {
  const { money } = useMoney();
  return (
    <Section title="Largest assets">
      <TableCard>
        <Table aria-label="Largest assets">
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>Type</TableHead>
              <TableHead>Country</TableHead>
              <TableHead numeric>Value</TableHead>
              <TableHead numeric className="py-1.5 whitespace-normal">Share of the net asset value</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((item, place) => (
              <TableRow key={place}>
                <TableCell className="whitespace-normal">{item.symbol ? `${item.name} (${item.symbol})` : item.name}</TableCell>
                <TableCell className="whitespace-normal">{assetTypeWords(item.type)}</TableCell>
                <TableCell>{countryText(item.country, item.instrumentId)}</TableCell>
                <TableCell numeric>{money(item.value, currency)}</TableCell>
                <TableCell numeric>{shareText(item.percentOfNetAssetValue)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableCard>
      {totalPercent === null ? null : (
        <Muted>
          {`Together ${quarterPercent(totalPercent)} of the net asset value. The list can come to more than 100%, since the fund owes something on most days.`}
        </Muted>
      )}
    </Section>
  );
}

function RiskIndicator({ risk }: { risk: FundUpdateFigures["riskIndicator"] }) {
  const { category, annualisedStandardDeviationPercent: deviation, stated } = risk;
  return (
    <Section title="Risk indicator">
      <div className="flex flex-col gap-1 text-sm">
        {stated ? (
          <>
            <p className="break-words whitespace-pre-line">{`Stated by your firm: category ${stated.category}. ${stated.basis}`}</p>
            <Muted>The document prints the stated category. What the platform worked out is beside it.</Muted>
          </>
        ) : null}
        {category === null ? null : <p>{`Risk category ${category} of 7`}</p>}
        {category === null || deviation === null ? null : <p>{`Annualised standard deviation ${quarterPercent(deviation)}`}</p>}
        <p>{riskBasisWords(risk)}</p>
      </div>
    </Section>
  );
}

function Notes({ notes, quarterEnd }: { notes: string[]; quarterEnd: string }) {
  const { fund, base } = useFundUpdatesPage();
  return (
    <Section title="Notes the document carries">
      <ul className="flex list-disc flex-col gap-1 pl-5 text-sm">
        {noteLines(notes, { quarterEnd, taxFrom: fund.multiRatePieFrom, taxTo: fund.multiRatePieTo }).map((line) => <li key={line}>{line}</li>)}
      </ul>
      <Muted>
        {"The texts of the document are those of the tab "}
        <Link to={`${base}/texts`} className={recordLinkClass}>Texts</Link>
        {" as they are when it is made."}
      </Muted>
    </Section>
  );
}

/** The sections about what the fund holds, and what stands beside the figures. */
export function QuarterEndAssets({ figures, quarterEnd }: { figures: FundUpdateFigures; quarterEnd: string }) {
  const { fund } = useFundUpdatesPage();
  return (
    <>
      <Example example={figures.example} currency={figures.currency} />
      <ActualMix mix={figures.actualMix} currency={figures.currency} />
      <TargetMixOfQuarter mix={figures.targetMix} />
      <LargestAssets assets={figures.topAssets} currency={figures.currency} />
      <RiskIndicator risk={figures.riskIndicator} />
      <Section title="Market index">
        <Muted>Not available: the platform holds no market index.</Muted>
      </Section>
      {figures.pricingErrors.length > 0 ? (
        <Section title="Pricing errors">
          <PricingErrorSentences fundId={fund.id} errors={figures.pricingErrors} />
        </Section>
      ) : null}
      <Notes notes={figures.notes} quarterEnd={quarterEnd} />
    </>
  );
}

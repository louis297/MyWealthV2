import { TextField } from "@/components/portal";
import { ChoiceBox } from "@/features/dueDiligence/formFields";
import { FieldMessages } from "@/features/dueDiligence/problems";
import { FormPart, numberOf, numberProblems } from "@/features/managedFunds/formParts";
import type { PricingTerms } from "@/features/managedFunds/managedFundsApi";
import { formatAmount } from "@/shared/format/money";

export const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

/** The nine fields as they are typed. */
export type TermsDraft = { pricingWeekdays: string[] } & Record<Exclude<keyof PricingTerms, "pricingWeekdays">, string>;

/** fund-units R9, fund-dealing R4, fund-pricing-errors R4: the names the server gives a 400 of each. */
export const termsFieldNames = [
  "PricingWeekdays", "PriceDecimals", "UnitDecimals", "PriceMoveLimitPercent", "CutOffTime", "MinimumApplicationAmount", "MinimumHoldingUnits",
  "PricingErrorThresholdPercent", "MinimumCompensationAmount",
];

/** The starting values of a first row (fund-units R9, fund-dealing R4, fund-pricing-errors R4). */
export const startingTerms: PricingTerms = {
  pricingWeekdays: weekdays.slice(0, 5),
  priceDecimals: 4,
  unitDecimals: 4,
  priceMoveLimitPercent: 5,
  cutOffTime: "02:00",
  minimumApplicationAmount: 0,
  minimumHoldingUnits: 0,
  pricingErrorThresholdPercent: 0.3,
  minimumCompensationAmount: 0,
};

export const termsDraft = (terms: PricingTerms): TermsDraft => ({
  pricingWeekdays: terms.pricingWeekdays,
  priceDecimals: String(terms.priceDecimals),
  unitDecimals: String(terms.unitDecimals),
  priceMoveLimitPercent: String(terms.priceMoveLimitPercent),
  cutOffTime: terms.cutOffTime,
  minimumApplicationAmount: String(terms.minimumApplicationAmount),
  minimumHoldingUnits: String(terms.minimumHoldingUnits),
  // "0.30": the two decimals the server keeps.
  pricingErrorThresholdPercent: formatAmount(terms.pricingErrorThresholdPercent, 2),
  minimumCompensationAmount: String(terms.minimumCompensationAmount),
});

/** What the form refuses before it sends: the server fills a null with a starting value, and what was typed would be lost (FU16). */
export const termsProblems = (draft: TermsDraft) =>
  numberProblems({
    PriceDecimals: draft.priceDecimals,
    UnitDecimals: draft.unitDecimals,
    PriceMoveLimitPercent: draft.priceMoveLimitPercent,
    MinimumApplicationAmount: draft.minimumApplicationAmount,
    MinimumHoldingUnits: draft.minimumHoldingUnits,
    PricingErrorThresholdPercent: draft.pricingErrorThresholdPercent,
    MinimumCompensationAmount: draft.minimumCompensationAmount,
  });

/** The fields as a body has them. An empty number is sent as null: the server asks for it or gives it its starting value. */
export const termsOf = (draft: TermsDraft) =>
  ({
    pricingWeekdays: weekdays.filter((day) => draft.pricingWeekdays.includes(day)),
    priceDecimals: numberOf(draft.priceDecimals),
    unitDecimals: numberOf(draft.unitDecimals),
    priceMoveLimitPercent: numberOf(draft.priceMoveLimitPercent),
    cutOffTime: draft.cutOffTime,
    minimumApplicationAmount: numberOf(draft.minimumApplicationAmount),
    minimumHoldingUnits: numberOf(draft.minimumHoldingUnits),
    pricingErrorThresholdPercent: numberOf(draft.pricingErrorThresholdPercent),
    minimumCompensationAmount: numberOf(draft.minimumCompensationAmount),
  }) as PricingTerms;

/** adviser-portal-managed-funds: the fields of a row of pricing settings, in the form of the units and in the form of a row. */
export function PricingTermsFields({
  draft,
  onChange,
  currency,
  fields,
}: {
  draft: TermsDraft;
  onChange: (draft: TermsDraft) => void;
  currency: string;
  fields: Record<string, string[]>;
}) {
  const set = (key: Exclude<keyof PricingTerms, "pricingWeekdays">) => (event: { target: { value: string } }) =>
    onChange({ ...draft, [key]: event.target.value });
  return (
    <>
      <fieldset className="flex flex-col gap-2">
        <legend className="mb-2 text-sm font-medium">Pricing days</legend>
        <div className="flex flex-wrap gap-x-4 gap-y-2">
          {weekdays.map((day) => (
            <ChoiceBox
              key={day}
              id={`pricing-day-${day}`}
              label={day}
              checked={draft.pricingWeekdays.includes(day)}
              onChange={(on) =>
                onChange({
                  ...draft,
                  pricingWeekdays: on ? [...draft.pricingWeekdays, day] : draft.pricingWeekdays.filter((item) => item !== day),
                })}
            />
          ))}
        </div>
        <FieldMessages messages={fields.PricingWeekdays} />
      </fieldset>
      <FormPart messages={fields.PriceDecimals}>
        <TextField id="price-decimals" width="short" label="Price decimals" type="number" min={0} max={8} value={draft.priceDecimals} onChange={set("priceDecimals")} />
      </FormPart>
      <FormPart messages={fields.UnitDecimals}>
        <TextField id="unit-decimals" width="short" label="Unit decimals" type="number" min={0} max={8} value={draft.unitDecimals} onChange={set("unitDecimals")} />
      </FormPart>
      <FormPart messages={fields.PriceMoveLimitPercent} hints={["A price that moves by more than this from the last published price is held."]}>
        <TextField id="price-move-limit" width="short" label="Price move limit (%)" inputMode="decimal" value={draft.priceMoveLimitPercent} onChange={set("priceMoveLimitPercent")} />
      </FormPart>
      <FormPart messages={fields.CutOffTime} hints={["An instruction entered after this time gets the price of the next pricing day."]}>
        <TextField id="cut-off-time" width="short" type="time" label="Cut-off time (UTC)" value={draft.cutOffTime} onChange={set("cutOffTime")} />
      </FormPart>
      <FormPart messages={fields.MinimumApplicationAmount}>
        <TextField id="least-application" label={`Least application (${currency})`} inputMode="decimal" value={draft.minimumApplicationAmount} onChange={set("minimumApplicationAmount")} />
      </FormPart>
      <FormPart messages={fields.MinimumHoldingUnits}>
        <TextField id="least-holding" label="Least holding (units)" inputMode="decimal" value={draft.minimumHoldingUnits} onChange={set("minimumHoldingUnits")} />
      </FormPart>
      {/* adviser-portal-fund-pricing-errors PE28. */}
      <FormPart
        messages={fields.PricingErrorThresholdPercent}
        hints={[
          "A day of a pricing error is shown as at or above the threshold when its published price differs from the correct price by this much or more. Your firm still says whether an error is material.",
        ]}
      >
        <TextField
          id="materiality-threshold" width="short" label="Materiality threshold (%)" inputMode="decimal"
          value={draft.pricingErrorThresholdPercent} onChange={set("pricingErrorThresholdPercent")}
        />
      </FormPart>
      <FormPart
        messages={fields.MinimumCompensationAmount}
        hints={["An account whose difference is below this amount is issued and paid nothing, and is told so. 0 is no minimum."]}
      >
        <TextField
          id="least-compensation" label={`Least compensation (${currency})`} inputMode="decimal" value={draft.minimumCompensationAmount}
          onChange={set("minimumCompensationAmount")}
        />
      </FormPart>
    </>
  );
}

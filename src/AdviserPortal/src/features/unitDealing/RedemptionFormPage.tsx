import { useState } from "react";
import { Muted, SegmentedField, TextField } from "@/components/portal";
import { useAccountPage } from "@/features/accounts/AccountDetailPage";
import { useGetAccountHoldingsQuery } from "@/features/accounts/accountsApi";
import { FormPart, numberOf } from "@/features/managedFunds/formParts";
import { useMoney } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { type Asked, DealingForm } from "@/features/unitDealing/DealingForm";
import { formWords } from "@/features/unitDealing/dealingText";
import { moneyFor, unitsFor } from "@/features/unitDealing/estimate";
import type { DealingFund, RedemptionForm } from "@/features/unitDealing/unitDealingApi";

const words = {
  title: "Redeem units",
  noFund: () => "This account holds no units of a managed fund.",
  action: "Enter redemption",
  one: "A redemption",
  stays: "its units stay reserved",
  reserved:
    "The units stay in the account until the redemption is dealt. The money can buy at once when it is dealt, and can be withdrawn once the fund has paid it into the client money account.",
};

const forms: RedemptionForm[] = ["Units", "Amount", "All"];

/** adviser-portal-fund-dealing "The form of a redemption" (UD9 to UD11). */
export function RedemptionFormPage() {
  const { account, places } = useAccountPage();
  const { money } = useMoney();
  const holdings = useGetAccountHoldingsQuery(account.id);
  const [form, setForm] = useState<RedemptionForm>("Units");
  const [units, setUnits] = useState("");
  const [amount, setAmount] = useState("");
  const [asUnits, asAmount] = [numberOf(units), numberOf(amount)];

  const heldOf = (fund: DealingFund) => holdings.data?.items.find((item) => item.instrumentId === fund.instrumentId)?.quantity ?? 0;
  /** A redemption that waits by amount or of all the units reserves every unit, and none is available then (fund-dealing R10). */
  const availableOf = (fund: DealingFund) => {
    const reserved = account.reservedUnits?.find((item) => item.managedFundId === fund.managedFundId)?.units ?? 0;
    return Math.max(0, Number((heldOf(fund) - reserved).toFixed(8)));
  };

  /** The server's words for what it would refuse (fund-dealing R6, R10). */
  function ask(fund: DealingFund): Asked {
    if (form === "All") {
      return { body: { kind: "Redemption", form } };
    }
    if (form === "Amount") {
      return asAmount !== null && asAmount > 0
        ? { body: { kind: "Redemption", form, amount: asAmount } }
        : { refused: { Amount: ["Amount must be greater than 0."] } };
    }
    if (asUnits === null || asUnits <= 0) {
      return { refused: { Units: ["Units must be greater than 0."] } };
    }
    const available = availableOf(fund);
    return asUnits <= available
      ? { body: { kind: "Redemption", form, units: asUnits } }
      : {
          refused: {
            Units: [`The account has ${available.toLocaleString("en-US", { maximumFractionDigits: 8 })} ${fund.symbol} available to redeem.`],
          },
        };
  }

  function estimate(fund: DealingFund | null) {
    const price = fund?.lastPrice?.price;
    if (!fund || price === undefined) {
      return null;
    }
    const taken = form === "All" ? heldOf(fund) : asUnits;
    const about =
      form === "Amount"
        ? asAmount !== null && asAmount > 0 && `${formatUnits(unitsFor(asAmount, price, fund.unitDecimals))} units`
        : taken !== null && taken > 0 && money(moneyFor(taken, price, places ?? 2), fund.baseCurrency);
    return about ? (
      <p className="text-sm">
        {`About ${about} at the last published price. An estimate only: the price of ${fund.nextPricingDay} is not known now.`}
      </p>
    ) : null;
  }

  if (!holdings.data && account.customerId !== null) {
    return <Muted>{holdings.isError ? "The holdings could not be read." : "Loading…"}</Muted>;
  }
  return (
    <DealingForm
      words={words}
      choose={(fund) => heldOf(fund) > 0}
      about={(fund) => (
        <>
          <p>{`Units held: ${formatUnits(heldOf(fund))}. Available to redeem: ${formatUnits(availableOf(fund))}.`}</p>
          {fund.minimumHoldingUnits > 0 ? (
            <p>{`Least holding: ${formatUnits(fund.minimumHoldingUnits)} units. A redemption that would leave fewer takes all the units.`}</p>
          ) : null}
        </>
      )}
      fields={(fund, messages) => (
        <>
          <SegmentedField
            id="redemption-form" label="How much" value={form} onChange={(value) => setForm(value as RedemptionForm)}
            options={forms.map((value) => ({ value, label: formWords[value] }))}
          />
          {form === "Units" ? (
            <FormPart messages={messages.Units}>
              <TextField id="redemption-units" label="Units" inputMode="decimal" value={units} onChange={(event) => setUnits(event.target.value)} />
            </FormPart>
          ) : form === "Amount" ? (
            <FormPart messages={messages.Amount}>
              <TextField
                id="redemption-amount" label={`Amount (${account.currency})`} inputMode="decimal" value={amount}
                onChange={(event) => setAmount(event.target.value)}
              />
            </FormPart>
          ) : null}
          {estimate(fund)}
        </>
      )}
      ask={ask}
    />
  );
}

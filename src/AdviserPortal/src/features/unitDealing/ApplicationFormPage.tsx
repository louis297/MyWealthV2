import { useState } from "react";
import { TextField } from "@/components/portal";
import { useAccountPage } from "@/features/accounts/AccountDetailPage";
import { FormPart, numberOf } from "@/features/managedFunds/formParts";
import { useMoney } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { type Asked, DealingForm } from "@/features/unitDealing/DealingForm";
import { unitsFor } from "@/features/unitDealing/estimate";
import type { DealingFund } from "@/features/unitDealing/unitDealingApi";

const words = {
  title: "Apply for units",
  noFund: (currency: string) => `No managed fund of your firm has units in ${currency}.`,
  action: "Enter application",
  one: "An application",
  stays: "its money stays reserved",
  reserved: "The amount is reserved in the account until the application is dealt. It is dealt two days after its pricing day at the earliest.",
};

/** adviser-portal-fund-dealing "The form of an application" (UD4 to UD8). */
export function ApplicationFormPage() {
  const { account } = useAccountPage();
  const { money } = useMoney();
  const [amount, setAmount] = useState("");
  const value = numberOf(amount);
  const withdrawable = account.withdrawableCash ?? 0;
  const inCurrency = (figure: number) => money(figure, account.currency);

  /** The server's words for what it would refuse (fund-dealing R9). */
  function refusal(fund: DealingFund): string | null {
    if (value === null || value <= 0) {
      return "Amount must be greater than 0.";
    }
    if (value < fund.minimumApplicationAmount) {
      return `The least application for ${fund.name} is ${inCurrency(fund.minimumApplicationAmount)}.`;
    }
    if (value <= withdrawable) {
      return null;
    }
    const [unsettled, unpaid] = [account.unsettledCash ?? 0, account.unpaidAdvisoryFee ?? 0];
    return [
      `The account's withdrawable cash is ${inCurrency(withdrawable)}.`,
      ...(unsettled > 0 ? [`${inCurrency(unsettled)} is from sales that have not settled.`] : []),
      ...(unpaid > 0 ? [`An advisory fee of ${inCurrency(unpaid)} is unpaid.`] : []),
    ].join(" ");
  }

  function ask(fund: DealingFund): Asked {
    const message = refusal(fund);
    return message === null ? { body: { kind: "Application", amount: value! } } : { refused: { Amount: [message] } };
  }

  function estimate(fund: DealingFund | null) {
    return fund?.lastPrice && value !== null && value > 0 ? (
      <p className="text-sm">
        {`About ${formatUnits(unitsFor(value, fund.lastPrice.price, fund.unitDecimals))} units at the last published price. An estimate only: the price of ${fund.nextPricingDay} is worked out after that day and is not known now.`}
      </p>
    ) : null;
  }

  return (
    <DealingForm
      words={words}
      choose={(fund) => fund.baseCurrency === account.currency}
      about={(fund) => (fund.minimumApplicationAmount > 0 ? <p>{`Least application: ${inCurrency(fund.minimumApplicationAmount)}`}</p> : null)}
      fields={(fund, messages) => (
        <>
          <FormPart messages={messages.Amount} hints={[`Withdrawable cash: ${inCurrency(withdrawable)}`]}>
            <TextField
              id="application-amount" label={`Amount (${account.currency})`} inputMode="decimal" value={amount}
              onChange={(event) => setAmount(event.target.value)}
            />
          </FormPart>
          {estimate(fund)}
        </>
      )}
      ask={ask}
    />
  );
}

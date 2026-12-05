import { useState } from "react";
import { Muted } from "@/components/portal";
import type { Account } from "@/features/accounts/accountsApi";
import { useGetAccountPerformanceQuery } from "@/features/performance/performanceApi";
import { type PeriodChoice, periodFrom } from "@/features/performance/periods";
import {
  badRequestMessage,
  PerformanceBody,
  PerformanceCards,
  ValueAndReturnSection,
} from "@/features/performance/ValueAndReturn";

/**
 * adviser-portal-performance "The account page" (D109): the section "Value and return" of a Custodial account, from
 * `GET /accounts/{id}/performance`, opened on 90 days counted back from its `valuedThrough`.
 */
export function AccountPerformanceSection({ account, decimalPlaces }: { account: Account; decimalPlaces?: number }) {
  const valuedThrough = account.valuedThrough ?? null;
  const [choice, setChoice] = useState<PeriodChoice>("90 days");
  const read = useGetAccountPerformanceQuery(
    { id: account.id, from: valuedThrough ? periodFrom(choice, valuedThrough) : undefined },
    { skip: valuedThrough === null },
  );

  if (valuedThrough === null || read.currentData?.status === "NotValued") {
    return (
      <ValueAndReturnSection choice={choice}>
        <Muted>Not valued yet. The first value appears two days after the account was opened.</Muted>
      </ValueAndReturnSection>
    );
  }

  const performance = read.currentData;
  return (
    <ValueAndReturnSection choice={choice} onChoose={setChoice} error={read.isError ? badRequestMessage(read.error) : null}>
      <PerformanceBody
        read={read}
        cards={
          performance && performance.status === "Ok" ? (
            <PerformanceCards
              performance={performance}
              choice={choice}
              decimalPlaces={decimalPlaces}
              reasonOf={() => "Some holdings were not valued on this day."}
              dateHref={(date) => `/accounts/${account.id}/valuation?date=${date}`}
              accountCurrency
            />
          ) : null
        }
      />
    </ValueAndReturnSection>
  );
}

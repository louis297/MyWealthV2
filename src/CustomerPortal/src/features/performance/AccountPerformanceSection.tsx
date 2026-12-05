import { useState } from "react";
import { Muted, Section } from "@/components/portal";
import type { Account } from "@/features/accounts/accountsApi";
import { useGetAccountPerformanceQuery } from "@/features/performance/performanceApi";
import { type PeriodChoice, periodFrom } from "@/features/performance/periods";
import { PerformanceChart, PeriodButtons, ReadState, YourReturn } from "@/features/performance/ValueAndReturn";

const title = "Value and return";

/**
 * customer-portal-performance "The page of an account" (C89–C91): the section "Value and return" of an account held on
 * the platform, from `GET /accounts/{id}/performance`, opened on 90 days counted back from its `valuedThrough`.
 */
export function AccountPerformanceSection({ account }: { account: Account }) {
  const valuedThrough = account.valuedThrough ?? null;
  const [choice, setChoice] = useState<PeriodChoice>("90 days");
  const read = useGetAccountPerformanceQuery(
    { id: account.id, from: valuedThrough ? periodFrom(choice, valuedThrough) : undefined },
    { skip: valuedThrough === null },
  );

  if (valuedThrough === null || read.currentData?.status === "NotValued") {
    return (
      <Section title={title}>
        <Muted>Not valued yet. The first value appears two days after the account was opened.</Muted>
      </Section>
    );
  }

  const performance = read.currentData?.status === "Ok" ? read.currentData : undefined;
  return (
    <Section title={title} actions={<PeriodButtons choice={choice} onChoose={setChoice} />}>
      {performance ? (
        <>
          <PerformanceChart
            title={title}
            performance={performance}
            dateHref={(date) => `/accounts/${account.id}/valuation?date=${date}`}
          />
          <YourReturn card performance={performance} notes={[`In ${performance.currency}, the currency of this account.`]} />
        </>
      ) : (
        <ReadState loading={read.currentData === undefined && !read.isError} failed={read.isError} />
      )}
    </Section>
  );
}

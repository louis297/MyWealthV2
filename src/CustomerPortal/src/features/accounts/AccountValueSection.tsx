import { Muted, Section } from "@/components/portal";
import { type Account, useGetAccountValuationsQuery } from "@/features/accounts/accountsApi";
import { AccountPerformanceSection } from "@/features/performance/AccountPerformanceSection";
import { ValueChart } from "@/shared/components/ValueChart";
import { addDays } from "@/shared/time/days";

/**
 * C47: an account held on the platform has the section "Value and return" (customer-portal-performance C89–C91).
 * C59: an account held elsewhere has the stored valuations of the 90 days up to its valued-through date once a closed
 * day of it is stored, and says that it has no return (C97).
 */
export function AccountValueSection({ account }: { account: Account }) {
  if (account.custodyMode === "Custodial") {
    return <AccountPerformanceSection account={account} />;
  }
  return <HeldElsewhereValueSection account={account} />;
}

function HeldElsewhereValueSection({ account }: { account: Account }) {
  const to = account.valuedThrough ?? null;
  const valuations = useGetAccountValuationsQuery(
    { id: account.id, from: to ? addDays(to, -89) : "", to: to ?? "" },
    { skip: to === null },
  );
  if (to === null) {
    return null;
  }
  const points = [...(valuations.data?.items ?? [])]
    .sort((left, right) => left.date.localeCompare(right.date))
    .map((item) => ({
      date: item.date,
      value: item.total,
      incomplete: item.complete ? null : "Some holdings could not be valued on this day.",
    }));
  const title = `Value over the 90 days to ${to}`;

  return (
    <Section title={title}>
      <Muted>
        {account.status === "Closed"
          ? `Shown up to ${to}.`
          : `Shown up to ${to}. Later days are added when your adviser's firm closes its records for them.`}
      </Muted>
      <Muted>No return is shown for an account held elsewhere.</Muted>
      {valuations.isLoading ? (
        <Muted>Loading…</Muted>
      ) : points.length > 0 ? (
        <ValueChart
          title={title}
          currency={account.currency}
          points={points}
          dateHref={(date) => `/accounts/${account.id}/valuation?date=${date}`}
        />
      ) : null}
    </Section>
  );
}

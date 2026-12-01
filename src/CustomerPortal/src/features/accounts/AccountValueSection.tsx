import { Muted, Section } from "@/components/portal";
import { type Account, useGetAccountValuationsQuery } from "@/features/accounts/accountsApi";
import { ValueChart } from "@/shared/components/ValueChart";
import { addDays } from "@/shared/time/days";

/**
 * C47, C59: the stored valuations of the 90 days up to the valued-through date. A Custodial account always has the
 * section; an account held elsewhere has it once a closed day of it is stored.
 */
export function AccountValueSection({ account }: { account: Account }) {
  const to = account.valuedThrough ?? null;
  const valuations = useGetAccountValuationsQuery(
    { id: account.id, from: to ? addDays(to, -89) : "", to: to ?? "" },
    { skip: to === null },
  );
  const points = [...(valuations.data?.items ?? [])]
    .sort((left, right) => left.date.localeCompare(right.date))
    .map((item) => ({
      date: item.date,
      value: item.total,
      incomplete: item.complete ? null : "Some holdings could not be valued on this day.",
    }));
  const external = account.custodyMode !== "Custodial";
  const title = external && to ? `Value over the 90 days to ${to}` : "Value over the last 90 days";

  return (
    <Section title={title}>
      {external && to ? (
        <Muted>
          {account.status === "Closed"
            ? `Shown up to ${to}.`
            : `Shown up to ${to}. Later days are added when your adviser's firm closes its records for them.`}
        </Muted>
      ) : null}
      {to === null ? (
        <Muted>Not valued yet. The first value appears two days after the account was opened.</Muted>
      ) : valuations.isLoading ? (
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

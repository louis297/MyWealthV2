import { Link } from "react-router";
import { Muted, Section } from "@/components/portal";
import { type Account, useGetAccountValuationsQuery } from "@/features/accounts/accountsApi";
import { isCustodial } from "@/features/accounts/custodyRules";
import { ValueChart } from "@/shared/components/ValueChart";
import { addDays } from "@/shared/time/days";

/**
 * D109: the stored valuations of the 90 days up to the valued-through date. A Custodial account always has the
 * section; an External account has it once a closed day of it is stored (stored days SD1-SD3).
 */
export function AccountValueSection({ account, decimalPlaces }: { account: Account; decimalPlaces?: number }) {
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
      incomplete: item.complete ? null : "Some holdings were not valued on this day.",
    }));
  const external = !isCustodial(account);
  const title = external && to ? `Value over the 90 days to ${to}` : "Value over the last 90 days";

  return (
    <Section title={title}>
      {external && to ? (
        <Muted>
          {`Stored for days in the closed period only, through ${to} UTC. For a later day, open `}
          <Link to={`/accounts/${account.id}/valuation`} className="underline">
            Value on a day
          </Link>
          .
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
          decimalPlaces={decimalPlaces}
          points={points}
          header="keyFigure"
          legend="Some holdings were not valued on this day"
          dateHref={(date) => `/accounts/${account.id}/valuation?date=${date}`}
        />
      ) : null}
    </Section>
  );
}

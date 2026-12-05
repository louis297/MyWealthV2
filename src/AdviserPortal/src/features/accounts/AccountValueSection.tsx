import { Link } from "react-router";
import { Muted, Section } from "@/components/portal";
import { type Account, useGetAccountValuationsQuery } from "@/features/accounts/accountsApi";
import { isCustodial } from "@/features/accounts/custodyRules";
import { AccountPerformanceSection } from "@/features/performance/AccountPerformanceSection";
import { ValueChart } from "@/shared/components/ValueChart";
import { addDays } from "@/shared/time/days";

/**
 * D109: a Custodial account has the section "Value and return" (adviser-portal-performance). An External account has
 * the stored valuations of the 90 days up to its valued-through date once a closed day of it is stored (stored days
 * SD1-SD3), and says that it has no return (RT18).
 */
export function AccountValueSection({ account, decimalPlaces }: { account: Account; decimalPlaces?: number }) {
  if (isCustodial(account)) {
    return <AccountPerformanceSection account={account} decimalPlaces={decimalPlaces} />;
  }
  return <ExternalValueSection account={account} decimalPlaces={decimalPlaces} />;
}

function ExternalValueSection({ account, decimalPlaces }: { account: Account; decimalPlaces?: number }) {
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
      incomplete: item.complete ? null : "Some holdings were not valued on this day.",
    }));
  const title = `Value over the 90 days to ${to}`;

  return (
    <Section title={title}>
      <Muted>
        {`Stored for days in the closed period only, through ${to} UTC. For a later day, open `}
        <Link to={`/accounts/${account.id}/valuation`} className="underline">
          Value on a day
        </Link>
        .
      </Muted>
      <Muted>No return is shown: a return is worked out for Custodial accounts only.</Muted>
      {valuations.isLoading ? (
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

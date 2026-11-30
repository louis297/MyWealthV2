import { outsideDateOf, outsideDayEndText, type OutsideDateItem } from "@/features/transactions/outsideDate";
import { formatInstant } from "@/shared/time/instant";

/**
 * adviser-portal-outside-date OD1, OD2: the "Booked at" cell of the two activity lists. A Transaction booked on its
 * outside date shows that date with "UTC" and the end of that day in local time; every other shows `bookedAt`.
 */
export function BookedAtCell({ item }: { item: OutsideDateItem }) {
  const outside = outsideDateOf(item);
  if (!outside) {
    return <>{formatInstant(item.bookedAt)}</>;
  }
  return (
    <>
      <p>{`${outside.date} UTC`}</p>
      <p className="text-muted-foreground text-xs">{`End of the ${outside.dateName}, ${outsideDayEndText(outside.date)}`}</p>
    </>
  );
}

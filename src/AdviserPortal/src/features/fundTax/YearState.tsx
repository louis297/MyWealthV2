import { yearStateOf } from "@/features/fundTax/fundTaxText";
import { waitsClass } from "@/features/managedFunds/fundText";

/** How far a tax year has come, in the tone of something that waits while it is not final. */
export function YearState({ year }: { year: { final: boolean; through: string | null } }) {
  const { words, waits } = yearStateOf(year);
  return <span className={waits ? waitsClass : undefined}>{words}</span>;
}

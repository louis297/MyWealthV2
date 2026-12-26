import { Link } from "react-router";
import { Muted } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { noUnitSentence } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { cn } from "cn";

/** What a tab about the units shows for a fund that has none (FU15). */
export function NoUnit() {
  const { base, mayChange } = useFundPage();
  return (
    <div className="flex flex-col items-start gap-3">
      <Muted>{noUnitSentence}</Muted>
      {mayChange ? <Link to={`${base}/unit/new`} className={cn(buttonVariants({ size: "sm" }))}>Set up the units</Link> : null}
    </div>
  );
}

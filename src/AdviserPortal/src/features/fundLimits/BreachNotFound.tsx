import { Link } from "react-router";
import { Muted, recordLinkClass } from "@/components/portal";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";

export function AllBreaches() {
  const { base } = useFundLimitsPage();
  return <Link to={base} className={recordLinkClass}>All breaches</Link>;
}

export function BreachNotFound() {
  return (
    <div className="flex flex-col gap-2 text-sm">
      <Muted>Not found</Muted>
      <p><AllBreaches /></p>
    </div>
  );
}

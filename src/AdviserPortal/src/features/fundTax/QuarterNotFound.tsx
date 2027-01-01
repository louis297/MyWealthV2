import { Link } from "react-router";
import { Muted, recordLinkClass } from "@/components/portal";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";

/** An address that names no quarter of the fund (adviser-portal-fund-tax "The page of a quarter"). */
export function QuarterNotFound() {
  const { base } = useFundTaxPage();
  return (
    <div className="flex flex-col gap-1 text-sm">
      <Muted>This quarter was not found.</Muted>
      <p>
        <Link to={`${base}/quarters`} className={recordLinkClass}>All quarters</Link>
      </p>
    </div>
  );
}

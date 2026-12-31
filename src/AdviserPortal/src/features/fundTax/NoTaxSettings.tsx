import { Link } from "react-router";
import { recordLinkClass } from "@/components/portal";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";

/**
 * adviser-portal-fund-income "The tabs": what a tab other than Overview, and a page under one, shows for a fund with no tax settings.
 * It sends no read of its own then.
 */
export function NoTaxSettings() {
  const { base } = useFundTaxPage();
  return (
    <p className="text-sm text-muted-foreground">
      {"This fund has no tax settings. "}
      <Link to={base} className={recordLinkClass}>Overview</Link>
    </p>
  );
}

import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";

/** adviser-portal-fund-tax-statements "The page of a tax year". */
export function FundTaxYearPage() {
  const { settings } = useFundTaxPage();
  return settings ? null : <NoTaxSettings />;
}

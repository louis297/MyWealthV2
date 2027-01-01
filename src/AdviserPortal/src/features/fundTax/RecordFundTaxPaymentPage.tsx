import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";

/** adviser-portal-fund-tax. Its content comes with the behaviour that draws it. */
export function RecordFundTaxPaymentPage() {
  const { settings } = useFundTaxPage();
  return settings ? null : <NoTaxSettings />;
}

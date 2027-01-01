import { Link } from "react-router";
import { recordLinkClass, Section } from "@/components/portal";
import { useGetAccountFundTaxLinesQuery } from "@/features/fundTax/fundTaxApi";
import { outcomeWords, quarterName } from "@/features/fundTax/fundTaxText";

/**
 * adviser-portal-fund-tax FT30, on the tab Holdings: the latest quarter that a managed fund worked out for the account, with the link to
 * all of them. Nothing for an account with none, which is most accounts.
 */
export function FundTaxOfAccount({ accountId }: { accountId: string }) {
  const { data } = useGetAccountFundTaxLinesQuery({ accountId, pageSize: 1 });
  const latest = data?.items[0];
  if (!data || !latest) {
    return null;
  }
  return (
    <Section title="Tax of managed funds">
      <p className="text-sm">
        {`Latest: ${quarterName(latest)} of ${latest.managedFundName}: ${outcomeWords[latest.outcome ?? ""] ?? latest.outcome}.`}
      </p>
      <p className="text-sm">
        <Link to={`/accounts/${accountId}/fund-tax`} className={recordLinkClass}>{`Tax of managed funds (${data.totalCount})`}</Link>
      </p>
    </Section>
  );
}

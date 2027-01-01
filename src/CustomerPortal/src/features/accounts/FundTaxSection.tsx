import { useState } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, Section, SelectField } from "@/components/portal";
import { SelectItem } from "@/components/ui/select";
import { useGetFundTaxSummariesQuery } from "@/features/accounts/accountsApi";
import { FundTaxYear } from "@/features/accounts/FundTaxYear";
import { taxYearLabel } from "@/shared/time/taxYears";

/** customer-portal-fund-tax C164 to C170: what managed funds attributed to an account, one tax year at a time. Nothing is drawn when
 * there is none, or when the read failed. An account that holds no unit now keeps the years it held some. */
export function FundTaxSection({ accountId }: { accountId: string }) {
  const { data } = useGetFundTaxSummariesQuery(accountId);
  const [chosen, setChosen] = useState<number | null>(null);
  if (!data?.items.length) {
    return null;
  }

  // The server sends the latest tax year first.
  const years = [...new Set(data.items.map((summary) => summary.taxYear))];
  const year = chosen ?? years[0];
  return (
    <Section title="Fund tax">
      <Muted>
        This shows the income that a managed fund attributed to this account, the tax the fund paid for you and the credits it
        used. It is not tax advice. The rate a fund uses for you is under "Tax details" on your{" "}
        <Link to="/profile" className={recordLinkClass}>Profile</Link>.
      </Muted>
      {years.length > 1 ? (
        <div className="max-w-sm">
          <SelectField id="fund-tax-year" label="Tax year" value={String(year)} onChange={(event) => setChosen(Number(event.target.value))}>
            {years.map((item) => (
              <SelectItem key={item} value={String(item)}>{taxYearLabel(item)}</SelectItem>
            ))}
          </SelectField>
        </div>
      ) : (
        <p className="text-sm">{`Tax year ${taxYearLabel(year)}`}</p>
      )}
      {data.items.filter((summary) => summary.taxYear === year).map((summary) => (
        <FundTaxYear key={`${summary.managedFundId} ${year}`} summary={summary} />
      ))}
      {data.totalCount > 20 ? <Muted>The latest 20 are read. Ask your adviser about an older tax year.</Muted> : null}
    </Section>
  );
}

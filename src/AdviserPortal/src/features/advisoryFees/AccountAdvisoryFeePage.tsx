import { useState } from "react";
import { Link, useParams } from "react-router";
import { CheckField, Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAccountQuery } from "@/features/accounts/accountsApi";
import { isCustodial } from "@/features/accounts/custodyRules";
import { AdvisoryFeeDays } from "@/features/advisoryFees/AdvisoryFeeDays";
import { useGetAdvisoryFeeChargesQuery } from "@/features/advisoryFees/advisoryFeesApi";
import { AdvisoryFeeSummary, useAdvisoryFeeRates } from "@/features/advisoryFees/AdvisoryFeeSection";
import { chargeStatus, chargeStatusTone } from "@/features/advisoryFees/chargeStatus";
import { isNotFound } from "@/features/advisoryFees/problems";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { useGetAccountPortfolioQuery } from "@/features/portfolios/portfoliosApi";
import { Pager } from "@/shared/components/Pager";
import { formatMoney } from "@/shared/format/money";
import type { Account } from "@/features/accounts/accountsApi";

function Charges({ account, decimalPlaces }: { account: Account; decimalPlaces: number | undefined }) {
  const [page, setPage] = useState(1);
  const [unpaidOnly, setUnpaidOnly] = useState(false);
  const { data } = useGetAdvisoryFeeChargesQuery({ accountId: account.id, page, unpaid: unpaidOnly || undefined });
  const money = (value: number) => formatMoney(value, account.currency, decimalPlaces);
  const rows = data?.items ?? [];

  return (
    <div className="flex flex-col gap-3">
      <CheckField
        checked={unpaidOnly}
        onChange={(event) => {
          setUnpaidOnly(event.target.checked);
          setPage(1);
        }}
      >
        Unpaid only
      </CheckField>
      {data && rows.length === 0 ? <Muted>No advisory fee has been billed on this account yet.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Charges">
            <TableHeader>
              <TableRow>
                <TableHead>Period</TableHead>
                <TableHead numeric>Days</TableHead>
                <TableHead numeric>Average value</TableHead>
                <TableHead numeric>Charge</TableHead>
                <TableHead numeric>Collected</TableHead>
                <TableHead numeric>Waived</TableHead>
                <TableHead numeric>Unpaid</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.map((charge) => (
                <TableRow key={charge.id}>
                  <TableCell>
                    <Link to={`/accounts/${account.id}/advisory-fee/charges/${charge.id}`} className={recordLinkClass}>
                      {`${charge.periodFrom} to ${charge.periodTo}`}
                    </Link>
                  </TableCell>
                  <TableCell numeric>{charge.days}</TableCell>
                  <TableCell numeric>{money(charge.averageValue)}</TableCell>
                  <TableCell numeric>{money(charge.amount)}</TableCell>
                  <TableCell numeric>{money(charge.collectedAmount)}</TableCell>
                  <TableCell numeric>{charge.waivedAmount > 0 ? money(charge.waivedAmount) : "—"}</TableCell>
                  <TableCell numeric>
                    <span className={charge.unpaidAmount > 0 ? "text-destructive font-medium" : undefined}>
                      {money(charge.unpaidAmount)}
                    </span>
                  </TableCell>
                  <TableCell>
                    <StatusBadge status={chargeStatus(charge)} tone={chargeStatusTone(chargeStatus(charge))} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={setPage} />
    </div>
  );
}

function CustodialFee({ account, decimalPlaces }: { account: Account; decimalPlaces: number | undefined }) {
  const rates = useAdvisoryFeeRates(account);
  const open = account.status === "Open" && account.closure?.status !== "InProgress";
  const assignment = useGetAccountPortfolioQuery(account.id, { skip: !open });
  return (
    <>
      <Card>
        <CardContent>
          <AdvisoryFeeSummary
            account={account}
            rates={rates.data}
            followsPortfolio={assignment.isSuccess && assignment.data?.status === "Active"}
            decimalPlaces={decimalPlaces}
          />
        </CardContent>
      </Card>
      <Section title="Charges">
        <Charges account={account} decimalPlaces={decimalPlaces} />
      </Section>
      <Section title="Daily amounts">
        <AdvisoryFeeDays accountId={account.id} currency={account.currency} decimalPlaces={decimalPlaces} />
      </Section>
    </>
  );
}

/** FA21, FA22: `/accounts/:id/advisory-fee`, the advisory fee of one account. */
export function AccountAdvisoryFeePage() {
  const { id } = useParams();
  const account = useGetAccountQuery(id ?? "", { skip: !id });
  const currencies = useGetCurrenciesQuery();

  if (isNotFound(account.error)) {
    return <Muted>Not found</Muted>;
  }
  if (!account.data) {
    return <Muted>Loading…</Muted>;
  }
  const data = account.data;
  const places = currencies.data?.find((item) => item.code === data.currency)?.decimalPlaces;

  return (
    <Page>
      <PageHeading
        title="Advisory fee"
        description={
          <Link to={`/accounts/${data.id}`} className={recordLinkClass}>
            {data.name}
          </Link>
        }
      />
      {isCustodial(data) ? (
        <CustodialFee account={data} decimalPlaces={places} />
      ) : (
        <Muted>An External account pays no advisory fee.</Muted>
      )}
    </Page>
  );
}

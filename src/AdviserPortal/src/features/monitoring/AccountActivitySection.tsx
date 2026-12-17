import { Link } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAccountActivityQuery } from "@/features/monitoring/monitoringApi";
import { useMoney } from "@/features/monitoring/monitoringLabels";
import { formatInstant } from "@/shared/time/instant";

/**
 * adviser-portal-account-monitoring "The account activity": what a person puts beside "Expected deposits in a year"
 * (R35), for everyone who reads the record. It puts the two numbers side by side and compares them by no line, colour
 * or percent (point 4). The row Alerts is drawn only when the read carries it: an Adviser's read has none.
 */
export function AccountActivitySection({ customerId }: { customerId: string }) {
  const money = useMoney();
  const activity = useGetAccountActivityQuery(customerId, { skip: !customerId, refetchOnMountOrArgChange: true });
  if (activity.isError) {
    return (
      <Section title="Account activity">
        <Muted>The account activity could not be read.</Muted>
      </Section>
    );
  }
  if (!activity.data) {
    return (
      <Section title="Account activity">
        <Muted>Loading…</Muted>
      </Section>
    );
  }
  const data = activity.data;
  return (
    <Section title="Account activity">
      <Card>
        <CardContent className="flex flex-col gap-4">
          <p className="text-sm">{`From ${data.from} to ${data.to}, on Custodial accounts`}</p>
          <DetailGrid>
            <DetailItem label="Expected deposits">
              {data.expectedDeposits
                ? `${money(data.expectedDeposits.amount, data.expectedDeposits.currency)}${data.submission !== null ? ` (submission ${data.submission})` : ""}`
                : "No expectation on an approved record."}
            </DetailItem>
            <DetailItem label="Deposits">
              <span className="block">{`${data.deposits.count} deposits`}</span>
              {data.deposits.byCurrency.map((item) => (
                <span key={item.currency} className="block">
                  {money(item.amount, item.currency)}
                </span>
              ))}
              {data.deposits.folded ? (
                <span className="block">{`${money(data.deposits.folded.amount, data.deposits.folded.currency)} in the currency of the expectation`}</span>
              ) : null}
              {data.deposits.folded && !data.deposits.folded.complete ? (
                <span className="block text-xs text-muted-foreground">An amount had no exchange rate and is left out.</span>
              ) : null}
            </DetailItem>
            <DetailItem label="Payouts">
              <span className="block">{`${data.payouts.count} payouts`}</span>
              {data.payouts.byCurrency.map((item) => (
                <span key={item.currency} className="block">
                  {money(item.amount, item.currency)}
                </span>
              ))}
            </DetailItem>
            <DetailItem label="Transfers of securities">
              {`${data.inKindTransfers.in} in, ${data.inKindTransfers.out} out, ${data.inKindTransfers.changingOwner} that change the beneficial owner`}
            </DetailItem>
            {data.alerts ? (
              <DetailItem label="Alerts">
                <Link to={`/monitoring-alerts?customerId=${customerId}`} className={recordLinkClass}>
                  {`${data.alerts.open} open, ${data.alerts.closed} closed`}
                </Link>
              </DetailItem>
            ) : null}
          </DetailGrid>
          <div className="flex flex-col gap-2">
            <p className="text-sm font-medium">Payers</p>
            {data.payers.length === 0 ? (
              <Muted>No payer.</Muted>
            ) : (
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Payer name</TableHead>
                    <TableHead>Account</TableHead>
                    <TableHead>Deposits</TableHead>
                    <TableHead>Last on</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.payers.map((payer, index) => (
                    <TableRow key={`${payer.name}-${payer.account}-${index}`}>
                      <TableCell>{payer.name}</TableCell>
                      <TableCell>{payer.account}</TableCell>
                      <TableCell>{payer.deposits}</TableCell>
                      <TableCell>{payer.lastOn}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </div>
          {data.checkedThrough ? (
            <p className="text-xs text-muted-foreground">{`The platform checked the accounts through ${formatInstant(data.checkedThrough)}.`}</p>
          ) : null}
        </CardContent>
      </Card>
    </Section>
  );
}

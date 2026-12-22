import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { outcomeLabel, recommendationsInLine, recordStatus } from "@/features/advice/adviceRecordLabels";
import { type AdviceRecordLine, useGetCustomerAdviceRecordsQuery } from "@/features/advice/adviceRecordsApi";
import { adviceRoute, recordRoute, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { cn } from "cn";

/** A table of advice records in the order of the read, for the tab of one Customer and for the list of the firm. */
export function RecordsTable({ records, withCustomer }: { records: AdviceRecordLine[]; withCustomer?: boolean }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Advice records">
          <TableHeader>
            <TableRow>
              {withCustomer ? <TableHead>Customer</TableHead> : null}
              <TableHead>Title</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Given on</TableHead>
              <TableHead>By</TableHead>
              <TableHead>Recommendations</TableHead>
              <TableHead>Decision</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {records.map((record) => (
              <TableRow key={record.id}>
                {withCustomer ? (
                  <TableCell>
                    <Link to={adviceRoute(record.customer.id)} className={recordLinkClass}>
                      {record.customer.name}
                    </Link>
                  </TableCell>
                ) : null}
                <TableCell className="min-w-48 whitespace-normal">
                  <Link to={recordRoute(record.customer.id, record.id)} className={recordLinkClass}>
                    {record.title}
                  </Link>
                </TableCell>
                <TableCell>{recordStatus(record)}</TableCell>
                <TableCell>{record.givenOn ?? "—"}</TableCell>
                <TableCell>{record.givenBy ?? "—"}</TableCell>
                <TableCell>{recommendationsInLine(record)}</TableCell>
                <TableCell>{record.decision ? outcomeLabel(record.decision) : "—"}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-advice-records "The section Advice records" (AR1): the records of one Customer. */
export function AdviceRecordsSection({ customerId }: { customerId: string }) {
  const mayWrite = useMayWriteAdvice();
  const read = useGetCustomerAdviceRecordsQuery({ customerId }, { skip: !customerId, refetchOnMountOrArgChange: true });

  if (!read.data) {
    return (
      <Section title="Advice records">
        <Muted>{read.isError ? "The advice records could not be read." : "Loading…"}</Muted>
      </Section>
    );
  }

  return (
    <Section
      title="Advice records"
      actions={
        mayWrite ? (
          <Link to={adviceRoute(customerId, "/records/new")} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
            New advice record
          </Link>
        ) : null
      }
    >
      {read.data.items.length === 0 ? <Muted>No advice record yet.</Muted> : <RecordsTable records={read.data.items} />}
    </Section>
  );
}

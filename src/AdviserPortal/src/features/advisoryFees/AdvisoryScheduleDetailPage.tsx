import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading } from "@/components/portal";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { AdvisoryFeePreviewPanel, useAdvisoryFeePreview } from "@/features/advisoryFees/AdvisoryFeePreview";
import { useDeleteAdvisoryScheduleMutation, useGetAdvisoryScheduleQuery } from "@/features/advisoryFees/advisoryFeesApi";
import { advisoryInEffectMessage, advisoryTabLine } from "@/features/advisoryFees/advisoryFeeText";
import { isNotFound } from "@/features/advisoryFees/problems";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { problemErrors } from "@/features/fees/scheduleDraft";
import { canManageFees } from "@/features/session/roles";
import { advisoryFeeScheduleInEffect, problemCode } from "@/shared/api/problem";
import { formatMoney } from "@/shared/format/money";
import { cn } from "cn";

/** adviser-portal-advisory-fees FA7, FA9, FA10: `/fees/advisory/:id`, read only. */
export function AdvisoryScheduleDetailPage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const schedule = useGetAdvisoryScheduleQuery(id ?? "", { skip: !id });
  const currencies = useGetCurrenciesQuery();
  const [deleteSchedule] = useDeleteAdvisoryScheduleMutation();
  const [refused, setRefused] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);
  const data = schedule.data;
  const preview = useAdvisoryFeePreview(data ? { currency: data.currency, bands: data.bands } : null);

  async function onDelete() {
    if (!data) {
      return;
    }
    const question = `Delete this schedule? Days from ${data.effectiveFrom} will be charged at the schedule before it, or not at all if there is none.`;
    if (!window.confirm(question)) {
      return;
    }
    try {
      await deleteSchedule(data.id).unwrap();
      void navigate("/fees/advisory");
    } catch (error: unknown) {
      // FA9: branch on the code, not on 409 alone.
      if (problemCode(error) === advisoryFeeScheduleInEffect) {
        setRefused(true);
        setMessages([]);
        void schedule.refetch();
        return;
      }
      setMessages(problemErrors(error).general);
    }
  }

  if (isNotFound(schedule.error)) {
    return <Muted>Not found</Muted>;
  }

  if (!data) {
    return <Muted>Loading…</Muted>;
  }

  const manage = canManageFees(role);
  const pending = !data.inEffect && !refused;
  const places = currencies.data?.find((item) => item.code === data.currency)?.decimalPlaces;

  return (
    <Page className="max-w-2xl">
      <PageHeading
        title="Advisory fee schedule"
        description={advisoryTabLine}
        actions={
          manage && pending ? (
            <>
              <Link to={`/fees/advisory/${data.id}/edit`} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
                Edit
              </Link>
              <Button type="button" variant="destructive" size="sm" onClick={() => void onDelete()}>
                Delete
              </Button>
            </>
          ) : null
        }
      />
      {manage && !pending ? (
        <Alert>
          <AlertDescription>{advisoryInEffectMessage}</AlertDescription>
        </Alert>
      ) : null}
      <Messages messages={messages} />
      <Card>
        <CardContent className="flex flex-col gap-4">
          <DetailGrid>
            <DetailItem label="Currency">{data.currency}</DetailItem>
            <DetailItem label="Effective from">{`${data.effectiveFrom} UTC`}</DetailItem>
          </DetailGrid>
          <Table aria-label="Bands">
            <TableHeader>
              <TableRow>
                <TableHead numeric>From</TableHead>
                <TableHead numeric>Rate a year</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.bands.map((band) => (
                <TableRow key={band.from}>
                  <TableCell numeric>{formatMoney(band.from, data.currency, places)}</TableCell>
                  <TableCell numeric>{`${band.ratePercent}%`}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <AdvisoryFeePreviewPanel preview={preview} decimalPlaces={places} />
    </Page>
  );
}

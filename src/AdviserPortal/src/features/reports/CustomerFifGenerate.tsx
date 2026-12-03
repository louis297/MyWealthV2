import { type FormEvent, useState } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { FormActions, Messages, recordLinkClass, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { closedTaxYearLine, taxYearOptionLabel, useFreshCloseDate } from "@/features/reports/closedTaxYear";
import { useRequestReportMutation } from "@/features/reports/reportsApi";
import { canManagePeriodClose } from "@/features/session/roles";
import { reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

function problemMessages(error: unknown): string[] {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return [];
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string } }).data;
  if (data?.errors) {
    return Object.values(data.errors).flat();
  }
  if (data?.detail) {
    return [data.detail];
  }
  return [];
}

/**
 * The tax year form of the Customer page (D114, fif-report R27; D115, income-summary R34): one field, the tax year.
 * A closed tax year is marked, and a line under the select says whether the selected one is closed
 * (adviser-portal-closed-tax-year TY1-TY6). Generate is the same either way.
 */
export function CustomerFifGenerate({
  reportId,
  customerId,
  onQueued,
}: {
  reportId: string;
  customerId: string;
  onQueued?: (executionId: string) => void;
}) {
  const [years] = useState(() => reportableTaxYears());
  const [taxYear, setTaxYear] = useState(years.length > 0 ? String(years[0]) : "");
  const [messages, setMessages] = useState<string[]>([]);
  const [queued, setQueued] = useState(false);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const close = useFreshCloseDate();
  const role = useAppSelector((state) => state.session.currentUser?.role);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestReport({
        reportId,
        parameters: { customerId, taxYear: Number(taxYear) },
      }).unwrap();
      setMessages([]);
      setQueued(true);
      onQueued?.(created.id);
    } catch (error: unknown) {
      setQueued(false);
      if (isStatus(error, 404)) {
        setMessages(["Report is not available."]);
        return;
      }
      setMessages(problemMessages(error));
    }
  }

  if (queued) {
    return <p className="text-sm text-muted-foreground">Report queued</p>;
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <Messages messages={messages} />
      <SelectField
        id={`tax-year-${reportId}`}
        width="short"
        label="Tax year"
        value={taxYear}
        onChange={(event) => setTaxYear(event.target.value)}
        required
      >
        {years.map((year) => (
          <SelectItem key={year} value={String(year)}>
            {close.known ? taxYearOptionLabel(year, close.closedThrough) : taxYearLabel(year)}
          </SelectItem>
        ))}
      </SelectField>
      {close.known && taxYear !== "" ? (
        <p className="text-sm text-muted-foreground">
          {closedTaxYearLine(Number(taxYear), close.closedThrough)}
          {canManagePeriodClose(role) ? (
            <>
              {" "}
              <Link to="/period-close" className={recordLinkClass}>
                Period close
              </Link>
            </>
          ) : null}
        </p>
      ) : null}
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading || taxYear === ""}>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}

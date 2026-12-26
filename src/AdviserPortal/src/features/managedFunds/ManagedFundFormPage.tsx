import { type FormEvent, useState } from "react";
import { Link, useNavigate } from "react-router";
import { FormActions, Messages, Page, PageHeading, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { text } from "@/features/dueDiligence/formFields";
import { isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { FormPart } from "@/features/managedFunds/formParts";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import {
  type ManagedFundDetail,
  useChangeManagedFundMutation,
  useOpenManagedFundMutation,
} from "@/features/managedFunds/managedFundsApi";
import { utcDate } from "@/shared/time/days";
import { cn } from "cn";

const fieldNames = ["Name", "BaseCurrency", "StartDate", "SupervisorName", "CustodianName"];
const startDayHint = "The first day the fund is valued. It can be changed until the fund has an account or has been valued.";
const namesHint =
  "The names as your firm's governing document has them. They are printed on documents and checked against nothing.";

type Draft = { name: string; baseCurrency: string; startDate: string; supervisorName: string; custodianName: string };

/** The reason why the start day of a fund cannot be changed any more (managed-funds R10), or null. */
function startDayFixed(fund: ManagedFundDetail) {
  if (fund.accounts.length > 0) {
    return "The start day cannot be changed: the fund has an account.";
  }
  return fund.valuedThrough === null ? null : "The start day cannot be changed: the fund has been valued.";
}

/** The fields of a fund, new (with its base currency) or as it is. */
function FundForm({ fund, cancel, send }: { fund?: ManagedFundDetail; cancel: string; send: (draft: Draft) => Promise<void> }) {
  const currencies = useGetCurrenciesQuery();
  const [draft, setDraft] = useState<Draft>(() => ({
    name: fund?.name ?? "",
    baseCurrency: fund?.baseCurrency ?? "",
    startDate: fund?.startDate ?? utcDate(),
    supervisorName: fund?.supervisorName ?? "",
    custodianName: fund?.custodianName ?? "",
  }));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);
  const fixed = fund ? startDayFixed(fund) : null;
  const set = (key: keyof Draft) => (event: { target: { value: string } }) =>
    setDraft((current) => ({ ...current, [key]: event.target.value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      await send(draft);
    } catch (error: unknown) {
      setProblems(problemsOf(error, fieldNames));
    }
    setBusy(false);
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <Messages messages={problems.general} />
          <FormPart messages={problems.fields.Name} hints={fund?.unit ? [`The unit ${fund.unit.symbol} takes the new name too.`] : []}>
            <TextField id="fund-name" width="long" label="Name" maxLength={200} value={draft.name} onChange={set("name")} />
          </FormPart>
          {fund ? null : (
            <FormPart messages={problems.fields.BaseCurrency} hints={["The base currency cannot be changed later."]}>
              <SelectField id="fund-base-currency" width="short" label="Base currency" value={draft.baseCurrency} onChange={set("baseCurrency")}>
                {(currencies.data ?? []).map((item) => (
                  <SelectItem key={item.code} value={item.code}>{item.code}</SelectItem>
                ))}
              </SelectField>
            </FormPart>
          )}
          <FormPart messages={problems.fields.StartDate} hints={[fixed ?? startDayHint]}>
            <TextField
              id="fund-start-day" width="short" type="date" label="Start day" value={draft.startDate} disabled={fixed !== null}
              onChange={set("startDate")}
            />
          </FormPart>
          <FormPart messages={problems.fields.SupervisorName}>
            <TextField id="fund-supervisor" width="long" label="Supervisor" maxLength={200} value={draft.supervisorName} onChange={set("supervisorName")} />
          </FormPart>
          <FormPart messages={problems.fields.CustodianName} hints={[namesHint]}>
            <TextField id="fund-custodian" width="long" label="Custodian" maxLength={200} value={draft.custodianName} onChange={set("custodianName")} />
          </FormPart>
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={cancel} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

const details = (draft: Draft) => ({
  name: draft.name.trim(),
  startDate: draft.startDate,
  supervisorName: text(draft.supervisorName),
  custodianName: text(draft.custodianName),
});

/** adviser-portal-managed-funds "The form of a new fund" (FU4). */
export function NewManagedFundPage() {
  const navigate = useNavigate();
  const [open] = useOpenManagedFundMutation();

  async function send(draft: Draft) {
    const created = await open({ ...details(draft), baseCurrency: draft.baseCurrency }).unwrap();
    void navigate(`/managed-funds/${created.id}`);
  }

  return (
    <Page>
      <PageHeading title="New fund" />
      <FundForm cancel="/managed-funds" send={send} />
    </Page>
  );
}

/** The form of the details of a fund, under its header (FU7). After a 409 the fund is read again and the form starts from it. */
export function EditManagedFundForm() {
  const { fund, base, readAgain } = useFundPage();
  const navigate = useNavigate();
  const [change] = useChangeManagedFundMutation();
  const [changed, setChanged] = useState(false);

  async function send(draft: Draft) {
    setChanged(false);
    try {
      await change({ id: fund.id, body: { ...details(draft), rowVersion: fund.rowVersion } }).unwrap();
      void navigate(base);
    } catch (error: unknown) {
      if (!isConflict(error)) {
        throw error;
      }
      setChanged(true);
      readAgain();
    }
  }

  return (
    <Section title="Edit the details">
      <Messages messages={changed ? ["Another person changed this fund. Its details as they are now are below."] : []} />
      <FundForm key={fund.rowVersion} fund={fund} cancel={base} send={send} />
    </Section>
  );
}

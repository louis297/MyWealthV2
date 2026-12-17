import { type FormEvent, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router";
import { FormActions, Messages, Muted, Page, PageHeading, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { useGetCustomerQuery, useGetCustomersQuery } from "@/features/customers/customersApi";
import { localDay } from "@/features/dueDiligence/dueDiligenceLabels";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useGetMonitoringAlertsQuery, useOpenSuspicionRecordMutation } from "@/features/monitoring/monitoringApi";
import { ruleLabel } from "@/features/monitoring/monitoringLabels";
import { ownNote } from "@/features/monitoring/SuspicionRecordsPage";
import { cn } from "cn";

/** R25: a record names at most 50 alerts. */
const maxAlerts = 50;

/** The choice of a Customer by a search of name or email (point 10). */
function CustomerSearch({ onChoose }: { onChoose: (customer: { id: string; name: string }) => void }) {
  const [search, setSearch] = useState("");
  const term = search.trim();
  const found = useGetCustomersQuery({ search: term, pageSize: 10 }, { skip: term.length === 0 });
  return (
    <div className="flex flex-col gap-2">
      <TextField id="suspicion-customer" width="long" label="Customer" value={search} onChange={(event) => setSearch(event.target.value)} />
      {term && found.data ? (
        found.data.items.length === 0 ? (
          <Muted>No customer matches.</Muted>
        ) : (
          <div className="flex flex-col items-start gap-1">
            {found.data.items.map((customer) => (
              <Button key={customer.id} type="button" variant="ghost" size="sm" onClick={() => onChoose(customer)}>
                {`${customer.name}, ${customer.email}`}
              </Button>
            ))}
          </div>
        )
      ) : null}
    </div>
  );
}

/** The alerts of the Customer, open and closed, to name in the record. */
function AlertChoice({
  customerId,
  ticked,
  onTick,
  messages,
}: {
  customerId: string;
  ticked: string[];
  onTick: (id: string, on: boolean) => void;
  messages?: string[];
}) {
  const alerts = useGetMonitoringAlertsQuery({ customerId, pageSize: 100 }, { refetchOnMountOrArgChange: true });
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-2 text-sm font-medium">Alerts</legend>
      {alerts.data && alerts.data.items.length === 0 ? <Muted>This customer has no alert.</Muted> : null}
      {(alerts.data?.items ?? []).map((alert) => {
        const on = ticked.includes(alert.id);
        return (
          <div key={alert.id} className="flex items-start gap-2 text-sm">
            <input
              id={`suspicion-alert-${alert.id}`}
              type="checkbox"
              className="mt-0.5 size-4 shrink-0 accent-primary"
              checked={on}
              disabled={!on && ticked.length >= maxAlerts}
              onChange={(event) => onTick(alert.id, event.target.checked)}
            />
            <label htmlFor={`suspicion-alert-${alert.id}`}>{`${ruleLabel(alert.rule)}, raised ${localDay(alert.raisedAt)}`}</label>
          </div>
        );
      })}
      <p className="text-xs text-muted-foreground">A suspicion needs no alert. Naming an alert does not close it.</p>
      <FieldMessages messages={messages} />
    </fieldset>
  );
}

/**
 * adviser-portal-account-monitoring "The form": a new suspicion record of a Customer, with the day it was formed, the
 * grounds and the alerts it names. `?customerId=` and `?alerts=` come from the page of an alert; with no Customer the
 * form asks for one first. The grounds are held in the form and nowhere else (AB2).
 */
export function SuspicionRecordForm() {
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const addressed = params.get("customerId") ?? "";
  const named = useGetCustomerQuery(addressed, { skip: !addressed });
  const [chosen, setChosen] = useState<{ id: string; name: string } | null>(null);
  const [formedOn, setFormedOn] = useState("");
  const [grounds, setGrounds] = useState("");
  const [ticked, setTicked] = useState<string[]>(() => (params.get("alerts") ?? "").split(",").filter((id) => id));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [open, opening] = useOpenSuspicionRecordMutation();

  const customer = addressed ? (named.data ? { id: named.data.id, name: named.data.name } : null) : chosen;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!customer) {
      return;
    }
    setProblems(noProblems);
    try {
      const answer = await open({ customerId: customer.id, formedOn, grounds: grounds.trim(), alerts: ticked }).unwrap();
      void navigate(`/suspicion-records/${answer.id}`);
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["FormedOn", "Grounds", "Alerts"]));
    }
  }

  const fields = problems.fields;
  return (
    <Page>
      <PageHeading title="New suspicion record" />
      <Muted>{ownNote}</Muted>
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            {customer ? (
              <div className="flex flex-col gap-1 text-sm">
                <span className="font-medium">Customer</span>
                <span>{customer.name}</span>
              </div>
            ) : addressed ? (
              <Muted>Loading…</Muted>
            ) : (
              <CustomerSearch
                onChoose={(next) => {
                  setChosen(next);
                  setTicked([]);
                }}
              />
            )}
            <TextField id="suspicion-formed-on" width="short" type="date" label="Formed on" value={formedOn} onChange={(event) => setFormedOn(event.target.value)} />
            <p className="text-xs text-muted-foreground">The day the suspicion was formed.</p>
            <FieldMessages messages={fields.FormedOn} />
            <Field width="full">
              <FieldLabel htmlFor="suspicion-grounds">Grounds</FieldLabel>
              <Textarea id="suspicion-grounds" value={grounds} maxLength={4000} onChange={(event) => setGrounds(event.target.value)} />
              <p className="text-xs text-muted-foreground">What is suspected and why, in your firm's words.</p>
              <FieldMessages messages={fields.Grounds} />
            </Field>
            {customer ? (
              <AlertChoice
                customerId={customer.id}
                ticked={ticked}
                messages={fields.Alerts}
                onTick={(id, on) => setTicked((list) => (on ? [...list, id] : list.filter((item) => item !== id)))}
              />
            ) : null}
            <FormActions>
              <Button type="submit" disabled={opening.isLoading || !customer}>
                Open the record
              </Button>
              <Link to="/suspicion-records" className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Page>
  );
}

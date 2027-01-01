import { type FormEvent, useState } from "react";
import { CheckField, DetailGrid, DetailItem, FormActions, Messages, Muted, Section, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { CustomerIrdNumberForm, CustomerIrdNumberItem } from "@/features/interest/CustomerIrdNumber";
import { type TaxProfile, useGetCustomerTaxProfileQuery, useSetCustomerTaxProfileMutation } from "@/features/interest/interestApi";
import {
  basisWords,
  irdRemoveFirstSentence,
  irdStoredBesideSentence,
  residencyLabel,
  taxKindLabel,
  taxProfileConflictSentence,
} from "@/features/interest/interestText";
import { problemMessages, problemStatus } from "@/features/statementLines/statementLineLabels";

/** due-diligence-entities R37: the rates of a company, and the rate that applies with none chosen. */
const companyRates = [28, 33, 39];

function isCompany(rates: number[]) {
  return rates.length === companyRates.length && rates.every((rate, index) => rate === companyRates[index]);
}

/** D58: "Tax withheld from interest: RWT 17.5 % (chosen rate)". */
export function withholdingLine(profile: TaxProfile) {
  const { kind, ratePercent, basis } = profile.withholding;
  return `Tax withheld from interest: ${taxKindLabel(kind)} ${ratePercent} % (${basisWords(basis)})`;
}

function TaxProfileForm({
  customerId,
  profile,
  onDone,
}: {
  customerId: string;
  profile: TaxProfile;
  onDone: () => void;
}) {
  const [residency, setResidency] = useState<string>(profile.taxResidency);
  const [irdHeld, setIrdHeld] = useState(profile.irdNumberHeld);
  const [rate, setRate] = useState(profile.rwtRatePercent === null ? "" : String(profile.rwtRatePercent));
  const [fields, setFields] = useState<Record<string, string[]>>({});
  const [messages, setMessages] = useState<string[]>([]);
  const [save, { isLoading }] = useSetCustomerTaxProfileMutation();
  const rateAllowed = residency === "NewZealand" && irdHeld;
  // adviser-portal-due-diligence-entities "The tax profile form": the rates this Customer may choose are the read's (R38).
  const rates = [...(profile.rwtRates ?? [])].sort((a, b) => a - b);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      await save({
        customerId,
        body: {
          taxResidency: residency,
          irdNumberHeld: irdHeld,
          rwtRatePercent: rateAllowed && rate !== "" ? Number(rate) : null,
          rowVersion: profile.rowVersion,
        },
      }).unwrap();
      onDone();
    } catch (error: unknown) {
      if (problemStatus(error) === 409) {
        setFields({});
        setMessages([taxProfileConflictSentence]);
        return;
      }
      const result = problemMessages(error);
      const lower: Record<string, string[]> = {};
      for (const [key, value] of Object.entries(result.fields)) {
        lower[key.toLowerCase()] = value;
      }
      setFields(lower);
      setMessages(result.messages);
    }
  }

  return (
    <form className="flex flex-col gap-4" onSubmit={onSubmit}>
      <Messages messages={messages} />
      <SelectField id="tax-residency" label="Tax residency" value={residency} onChange={(event) => setResidency(event.target.value)}>
        <SelectItem value="NewZealand">New Zealand</SelectItem>
        <SelectItem value="Overseas">Overseas</SelectItem>
      </SelectField>
      <Messages messages={fields.taxresidency ?? []} />
      <CheckField checked={irdHeld} onChange={(event) => setIrdHeld(event.target.checked)}>
        The firm holds the IRD number
      </CheckField>
      {profile.irdNumber === null ? null : <p className="text-muted-foreground text-sm">{irdRemoveFirstSentence}</p>}
      <Messages messages={fields.irdnumberheld ?? []} />
      <SelectField id="rwt-rate" width="short" label="RWT rate" value={rateAllowed ? rate : ""} disabled={!rateAllowed}
        onChange={(event) => setRate(event.target.value)}>
        <SelectItem value="">No rate chosen</SelectItem>
        {rates.map((value) => (
          <SelectItem key={value} value={String(value)}>{`${value} %`}</SelectItem>
        ))}
      </SelectField>
      {isCompany(rates) ? (
        <p className="text-muted-foreground text-sm">With no rate chosen and the IRD number held, 28 % applies to a company.</p>
      ) : null}
      <Messages messages={fields.rwtratepercent ?? []} />
      <p className="text-muted-foreground text-sm">{irdStoredBesideSentence}</p>
      <FormActions>
        <Button type="submit" disabled={isLoading}>Save</Button>
        <Button type="button" variant="outline" onClick={onDone}>Cancel</Button>
      </FormActions>
    </form>
  );
}

/**
 * D58: the customer page's tax details, read from the tax profile and edited in place. The IRD number itself has actions of its own
 * (adviser-portal-fund-tax-statements, point 17).
 */
export function TaxDetailsSection({ customerId }: { customerId: string }) {
  const { data, refetch } = useGetCustomerTaxProfileQuery(customerId);
  const [editing, setEditing] = useState(false);
  const [storing, setStoring] = useState(false);

  if (!data) {
    return null;
  }

  return (
    <Section
      title="Tax details"
      actions={editing ? null : (
        <Button
          size="sm" variant="outline"
          onClick={() => {
            setStoring(false);
            setEditing(true);
          }}
        >
          Edit
        </Button>
      )}
    >
      <Card>
        <CardContent className="flex flex-col gap-3">
          {editing ? (
            <TaxProfileForm
              key={data.rowVersion ?? "new"}
              customerId={customerId}
              profile={data}
              onDone={() => {
                setEditing(false);
                void refetch();
              }}
            />
          ) : (
            <>
              {data.rowVersion === null ? <Muted>Not provided</Muted> : null}
              <DetailGrid>
                <DetailItem label="Tax residency">{residencyLabel(data.taxResidency)}</DetailItem>
                <DetailItem label="IRD number">
                  <CustomerIrdNumberItem customerId={customerId} profile={data} onForm={storing ? undefined : () => setStoring(true)} />
                </DetailItem>
                <DetailItem label="RWT rate">{data.rwtRatePercent === null ? "Not chosen" : `${data.rwtRatePercent} %`}</DetailItem>
              </DetailGrid>
              {storing ? <CustomerIrdNumberForm customerId={customerId} onClose={() => setStoring(false)} /> : null}
              <p className="text-sm">{withholdingLine(data)}</p>
            </>
          )}
        </CardContent>
      </Card>
    </Section>
  );
}

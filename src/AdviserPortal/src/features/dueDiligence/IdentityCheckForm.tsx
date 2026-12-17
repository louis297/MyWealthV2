import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  useAskIdentityCheckMutation,
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
} from "@/features/dueDiligence/dueDiligenceApi";
import { documentTypeLabel, legalName, partyName } from "@/features/dueDiligence/dueDiligenceLabels";
import { dueDiligenceRoute, partyRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { cannotAsk, type AskedState } from "@/features/dueDiligence/IdentityChecks";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { cn } from "cn";

const fieldNames = ["Document", "Consent"];

/** A page with a sentence in the place of the form, and the link back. */
function NoForm({ sentence, back, backLabel }: { sentence: string; back: string; backLabel: string }) {
  return (
    <Section title="Ask for an identity check">
      <p className="text-sm">{sentence}</p>
      <p className="text-sm">
        <Link to={back} className={recordLinkClass}>
          {backLabel}
        </Link>
      </p>
    </Section>
  );
}

/**
 * adviser-portal-due-diligence-identity-checks "The form of a check": the choice of a document and the consent the
 * person of the firm states, with what is sent, to whom and where (point 4). `?party=` asks for that party and returns
 * to its page; with none it is the Customer party's.
 */
export function IdentityCheckForm() {
  const { id = "" } = useParams();
  const [search] = useSearchParams();
  const partyParam = search.get("party");
  const navigate = useNavigate();
  const record = useGetDueDiligenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const evidence = useGetEvidenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const [ask, asking] = useAskIdentityCheckMutation();
  const [document, setDocument] = useState<string | null>(null);
  // Point 5: the day of the consent is typed, not opened on today's date.
  const [givenOn, setGivenOn] = useState("");
  const [how, setHow] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [stale, setStale] = useState(false);

  const tab = dueDiligenceRoute(id);
  if (record.isError || evidence.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || !evidence.data) {
    return <Muted>Loading…</Muted>;
  }
  const party = partyParam
    ? record.data.parties.find((item) => item.id === partyParam)
    : record.data.parties.find((item) => item.role === "Customer");
  if (partyParam && !party) {
    const former = evidence.data.parties.find((item) => item.id === partyParam && item.former);
    return former ? (
      <NoForm sentence="This party is not in the current submission." back={partyRoute(id, former.id)} backLabel="Back to the party" />
    ) : (
      <Muted>Not found</Muted>
    );
  }
  const evidenceParty = evidence.data.parties.find((item) => item.id === party?.id);
  if (!party || !evidenceParty) {
    return <NoForm sentence="Record the particulars first. Evidence belongs to a record." back={tab} backLabel="Back to Due diligence" />;
  }
  const forParty = party.role !== "Customer";
  const back = forParty ? partyRoute(id, party.id) : tab;
  const backLabel = forParty ? "Back to the party" : "Back to Due diligence";
  if (party.kind !== "Person") {
    return <NoForm sentence="An identity check is of a person. An entity has none." back={back} backLabel={backLabel} />;
  }
  const provider = evidence.data.identityCheckProvider;
  const person = party.person;
  const reason = cannotAsk(provider, person, evidenceParty.identityChecks ?? []);
  if (reason || !provider || !person) {
    return <NoForm sentence={reason ?? ""} back={back} backLabel={backLabel} />;
  }

  // What may be sent: an identity document of the party that holds a number (due-diligence-identity-checks R11).
  const documents = evidenceParty.documents.filter((item) => item.group === "Identity" && item.number !== null);
  const chosen = documents.find((item) => item.id === document);
  const name = legalName(person);
  const partyId = party.id;
  const rowVersion = record.data.rowVersion;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setStale(false);
    try {
      await ask({
        customerId: id,
        partyId,
        body: { document: chosen ? chosen.id : null, consent: { givenOn, how: how.trim() }, rowVersion },
      }).unwrap();
      const state: AskedState = { askedCheck: true };
      void navigate(back, { state });
    } catch (error: unknown) {
      if (isConflict(error)) {
        setStale(true);
        void record.refetch();
      } else {
        setProblems(problemsOf(error, fieldNames));
      }
    }
  }

  const fields = problems.fields;
  return (
    <Section title={forParty ? `Ask for an identity check of ${partyName(party)}` : "Ask for an identity check"}>
      {stale ? (
        <p className="text-sm text-status-attention-foreground">
          The record changed. Check the particulars below, then save again.
        </p>
      ) : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <p className="text-sm">
              {`To ${provider.connection}, which holds what it is sent in ${provider.countryName}: the name ${name} and the date of birth ${person.dateOfBirth}`}
              {chosen ? `, and the type, the country, the number and the expiry date of the ${documentTypeLabel(chosen.type)}` : ""}
              {". No address, no copy of a document and nothing else is sent."}
            </p>
            <fieldset className="flex flex-col gap-2">
              <legend className="mb-2 text-sm font-medium">Document</legend>
              <div className="flex items-start gap-2 text-sm">
                <input
                  id="dd-check-document-none"
                  type="radio"
                  name="dd-check-document"
                  className="mt-0.5 size-4 shrink-0 accent-primary"
                  checked={!chosen}
                  onChange={() => setDocument(null)}
                />
                <label htmlFor="dd-check-document-none">No document</label>
              </div>
              {documents.map((item) => {
                const label = [documentTypeLabel(item.type), item.issuingCountryName, item.number].filter((part) => part).join(", ");
                return (
                  <div key={item.id} className="flex items-start gap-2 text-sm">
                    <input
                      id={`dd-check-document-${item.id}`}
                      type="radio"
                      name="dd-check-document"
                      className="mt-0.5 size-4 shrink-0 accent-primary"
                      checked={chosen?.id === item.id}
                      onChange={() => setDocument(item.id)}
                    />
                    <label htmlFor={`dd-check-document-${item.id}`}>{label}</label>
                  </div>
                );
              })}
              <FieldMessages messages={fields.Document} />
            </fieldset>
            <TextField id="dd-consent-on" width="short" type="date" label="Consent given on" value={givenOn} onChange={(event) => setGivenOn(event.target.value)} />
            <TextField
              id="dd-consent-how"
              width="long"
              label="How the person agreed"
              placeholder="Signed application form, section 4."
              maxLength={500}
              value={how}
              onChange={(event) => setHow(event.target.value)}
            />
            <FieldMessages messages={fields.Consent} />
            {givenOn ? (
              <p className="text-sm font-medium">
                {`You are stating that ${name} agreed on ${givenOn} that their details are compared with electronic sources.`}
              </p>
            ) : null}
            <p className="text-xs text-muted-foreground">The platform records your statement. It holds no form and asks the customer nothing.</p>
            <FormActions>
              <Button type="submit" disabled={asking.isLoading}>
                Ask for the check
              </Button>
              <Link to={back} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

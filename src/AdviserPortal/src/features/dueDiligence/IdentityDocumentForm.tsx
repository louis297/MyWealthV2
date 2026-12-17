import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams, useSearchParams } from "react-router";
import { CheckField, FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { useGetCountriesQuery } from "@/features/countries/countriesApi";
import { useGetEvidenceQuery, useRecordDocumentMutation } from "@/features/dueDiligence/dueDiligenceApi";
import { identityDocumentTypes, supportingDocumentTypes } from "@/features/dueDiligence/dueDiligenceLabels";
import { documentRoute, dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { cn } from "cn";

const fieldNames = ["Type", "Description", "IssuingCountry", "Number", "IssueDate", "ExpiryDate", "CertifierName", "Capacity", "CertifiedOn"];

/** due-diligence-evidence R9: the types whose number is required, and whose expiry date is. */
const numberRequired = ["Passport", "TravelDocument", "NationalIdentityCard", "DriverLicence", "FirearmsLicence"];
const expiryRequired = ["Passport", "TravelDocument", "DriverLicence", "FirearmsLicence"];

function marked(label: string, required: boolean) {
  return required ? `${label} (required)` : label;
}

function text(value: string): string | null {
  const trimmed = value.trim();
  return trimmed === "" ? null : trimmed;
}

/**
 * adviser-portal-due-diligence "An identity document", "The form": the fields of a document and no file. The marks
 * follow due-diligence-evidence R9; the server decides. Copies are added on the page of the document (point 8).
 * adviser-portal-due-diligence-enhanced "The form of a document": `?group=supporting` opens the form of a supporting
 * document, with the seven types, a description that is marked required and no number (due-diligence-enhanced R21).
 */
export function IdentityDocumentForm() {
  const { id = "" } = useParams();
  const [search] = useSearchParams();
  const supporting = search.get("group") === "supporting";
  const navigate = useNavigate();
  const evidence = useGetEvidenceQuery(id, { skip: !id });
  const countries = useGetCountriesQuery();
  const [recordDocument, saving] = useRecordDocumentMutation();
  const [type, setType] = useState("");
  const [description, setDescription] = useState("");
  const [issuingCountry, setIssuingCountry] = useState("");
  const [number, setNumber] = useState("");
  const [issueDate, setIssueDate] = useState("");
  const [expiryDate, setExpiryDate] = useState("");
  const [certified, setCertified] = useState(false);
  const [certifierName, setCertifierName] = useState("");
  const [capacity, setCapacity] = useState("");
  const [certifiedOn, setCertifiedOn] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);

  if (evidence.isError) {
    return <Muted>The evidence could not be read.</Muted>;
  }
  if (!evidence.data) {
    return <Muted>Loading…</Muted>;
  }
  const party = evidence.data.parties[0];
  if (!party) {
    return <Muted>Record the particulars first. Evidence belongs to a record.</Muted>;
  }

  const bank = type === "BankDocument";
  const noNumber = bank || supporting;
  const types = supporting ? supportingDocumentTypes : identityDocumentTypes;
  const typeSentence = supportingDocumentTypes.find((item) => supporting && item.value === type)?.sentence;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    try {
      const created = await recordDocument({
        customerId: id,
        partyId: party.id,
        body: {
          type,
          description: text(description),
          issuingCountry: issuingCountry || null,
          number: noNumber ? null : text(number),
          issueDate: text(issueDate),
          expiryDate: text(expiryDate),
          certification: certified
            ? { certifierName: certifierName.trim(), capacity: capacity.trim(), certifiedOn }
            : null,
        },
      }).unwrap();
      void navigate(documentRoute(id, created.id));
    } catch (error: unknown) {
      setProblems(problemsOf(error, fieldNames));
    }
  }

  const fields = problems.fields;
  return (
    <Section title={supporting ? "Record a supporting document" : "Record an identity document"}>
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <SelectField id="dd-document-type" label="Type (required)" value={type} onChange={(event) => setType(event.target.value)}>
              {types.map((item) => (
                <SelectItem key={item.value} value={item.value}>
                  {item.label}
                </SelectItem>
              ))}
            </SelectField>
            {typeSentence ? <p className="text-xs text-muted-foreground">{typeSentence}</p> : null}
            <FieldMessages messages={fields.Type} />
            <TextField
              id="dd-document-description"
              width="long"
              label={marked("Description", supporting || type === "Other")}
              value={description}
              onChange={(event) => setDescription(event.target.value)}
            />
            {supporting ? (
              <p className="text-xs text-muted-foreground">What the document is, who issued it and what period it covers.</p>
            ) : null}
            <FieldMessages messages={fields.Description} />
            <SelectField
              id="dd-document-country"
              label={marked("Issued by", !supporting && type !== "" && type !== "Other")}
              value={issuingCountry}
              onChange={(event) => setIssuingCountry(event.target.value)}
            >
              <SelectItem value="">None</SelectItem>
              {(countries.data ?? []).map((country) => (
                <SelectItem key={country.code} value={country.code}>
                  {country.name}
                </SelectItem>
              ))}
            </SelectField>
            <FieldMessages messages={fields.IssuingCountry} />
            {supporting ? (
              <p className="text-sm text-muted-foreground">
                The number of an account, of a tax file or of a contract is not recorded.
              </p>
            ) : bank ? (
              <p className="text-sm text-muted-foreground">The number of a card or of an account is not recorded.</p>
            ) : (
              <TextField
                id="dd-document-number"
                label={marked("Number", numberRequired.includes(type))}
                value={number}
                autoComplete="off"
                onChange={(event) => setNumber(event.target.value)}
              />
            )}
            <FieldMessages messages={fields.Number} />
            <TextField id="dd-document-issue-date" width="short" type="date" label="Issue date" value={issueDate} onChange={(event) => setIssueDate(event.target.value)} />
            <FieldMessages messages={fields.IssueDate} />
            <TextField
              id="dd-document-expiry-date"
              width="short"
              type="date"
              label={marked("Expiry date", !supporting && expiryRequired.includes(type))}
              value={expiryDate}
              onChange={(event) => setExpiryDate(event.target.value)}
            />
            <FieldMessages messages={fields.ExpiryDate} />
            <CheckField checked={certified} onChange={(event) => setCertified(event.target.checked)}>
              This is a certified copy
            </CheckField>
            {certified ? (
              <>
                <TextField id="dd-certifier-name" label="Certified by" value={certifierName} onChange={(event) => setCertifierName(event.target.value)} />
                <FieldMessages messages={fields.CertifierName} />
                <TextField id="dd-certifier-capacity" label="Capacity" value={capacity} onChange={(event) => setCapacity(event.target.value)} />
                <FieldMessages messages={fields.Capacity} />
                <TextField id="dd-certified-on" width="short" type="date" label="Certified on" value={certifiedOn} onChange={(event) => setCertifiedOn(event.target.value)} />
                <FieldMessages messages={fields.CertifiedOn} />
              </>
            ) : null}
            <FormActions>
              <Button type="submit" disabled={saving.isLoading}>
                Save
              </Button>
              <Link to={dueDiligenceRoute(id)} className={cn(buttonVariants({ variant: "outline" }))}>
                Cancel
              </Link>
            </FormActions>
            <p className="text-xs text-muted-foreground">
              A document cannot be changed after it is saved. To correct one, remove it and record it again.
            </p>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

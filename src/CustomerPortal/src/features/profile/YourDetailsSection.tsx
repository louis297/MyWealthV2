import { DetailGrid, DetailItem, Muted, StatusBadge } from "@/components/portal";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { useGetMyDueDiligenceQuery, type MyDueDiligence } from "@/features/profile/profileApi";
import { formatInstant } from "@/shared/time/instant";

// customer-portal-due-diligence: what the firm holds of the Customer, in the Customer's words. The page says what the
// firm did; it names no rating, no level, no note, no person of the firm, no number and no restriction, and does not
// say that the firm declined anything (C107).

const notProvided = "Not provided yet";

/** The types of a document, from `type`. */
const documentTypes: Record<string, string> = {
  Passport: "Passport",
  TravelDocument: "Travel document",
  NationalIdentityCard: "National identity card",
  DriverLicence: "Driver licence",
  FirearmsLicence: "Firearms licence",
  BirthCertificate: "Birth certificate",
  CitizenshipCertificate: "Citizenship certificate",
  PhotoCard: "Photo card",
  BankDocument: "Bank document",
  GovernmentDocument: "Government document",
  Other: "Other document",
};

/** The local day of an instant. */
function day(iso: string) {
  return formatInstant(iso).slice(0, 10);
}

/** "Still needed", one line for each name, in the order of the spec; a missing particular is not also unverified. */
export function stillNeeded(read: MyDueDiligence): string[] {
  const unverified = read.parties[0]?.unverified ?? [];
  const missing = read.missing;
  const lines: string[] = [];
  if (missing.includes("FamilyName")) {
    lines.push("Your full legal name");
  }
  if (missing.includes("DateOfBirth")) {
    lines.push("Your date of birth");
  }
  if (missing.includes("Address")) {
    lines.push("Your home address");
  }
  if (missing.includes("Purpose")) {
    lines.push("Why you are investing with your firm");
  }
  const name = unverified.includes("Name") && !missing.includes("FamilyName");
  const dateOfBirth = unverified.includes("DateOfBirth") && !missing.includes("DateOfBirth");
  if (name && dateOfBirth) {
    lines.push("An identity document that shows your name and your date of birth");
  } else if (name) {
    lines.push("An identity document that shows your name");
  } else if (dateOfBirth) {
    lines.push("An identity document that shows your date of birth");
  }
  return lines;
}

function legalName(person: MyDueDiligence["parties"][number]["person"]) {
  return [person.firstName, person.middleNames, person.familyName].filter((part) => part).join(" ");
}

function Details({ read }: { read: MyDueDiligence }) {
  const approved = read.status === "Approved";
  const lines = stillNeeded(read);
  const person = read.parties[0]?.person;
  const documents = [...(read.parties[0]?.documents ?? [])].sort((a, b) => a.recordedAt.localeCompare(b.recordedAt));
  const sentence = approved
    ? "Your firm has approved your details."
    : lines.length > 0
      ? "Your firm is still collecting your details."
      : "Your firm has your details and is looking at them.";

  return (
    <>
      <div className="flex flex-col gap-1">
        <div>
          <StatusBadge status={approved ? "Approved" : "In progress"} tone={approved ? "done" : "progress"} />
        </div>
        <p className="text-sm">{sentence}</p>
      </div>
      <DetailGrid>
        <DetailItem label="Legal name">{person?.familyName ? legalName(person) : notProvided}</DetailItem>
        <DetailItem label="Date of birth">{person?.dateOfBirth ?? notProvided}</DetailItem>
        <DetailItem label="Address">
          {person?.address ? (
            <>
              {person.address.lines.map((line, index) => (
                <span key={index} className="block">
                  {line}
                </span>
              ))}
              <span className="block">{person.address.countryName}</span>
            </>
          ) : (
            notProvided
          )}
        </DetailItem>
      </DetailGrid>
      {lines.length > 0 ? (
        <div className="flex flex-col gap-1 text-sm">
          <p>Your adviser still needs:</p>
          <ul className="list-disc pl-5">
            {lines.map((line) => (
              <li key={line}>{line}</li>
            ))}
          </ul>
          <p className="text-muted-foreground">Your adviser will ask you for these. You cannot send them here.</p>
        </div>
      ) : null}
      <div className="flex flex-col gap-1 text-sm" data-slot="identity-documents">
        <p className="text-xs text-muted-foreground">Identity documents</p>
        {documents.length === 0 ? (
          <p>None recorded yet.</p>
        ) : (
          <ul>
            {documents.map((document, index) => (
              <li key={index}>{`${documentTypes[document.type] ?? "Other document"}, recorded ${day(document.recordedAt)}`}</li>
            ))}
          </ul>
        )}
      </div>
      {read.updatedAt ? <p className="text-xs text-muted-foreground">{`Last updated ${day(read.updatedAt)}`}</p> : null}
    </>
  );
}

/** customer-portal-due-diligence C101–C105: the section "Your details" of the Profile page, read only. */
export function YourDetailsSection() {
  const { data, isError } = useGetMyDueDiligenceQuery();

  return (
    <Card>
      <CardHeader>
        <CardTitle role="heading" aria-level={2}>
          Your details
        </CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        {isError ? <Muted>Your details could not be read.</Muted> : data ? <Details read={data} /> : <Muted>Loading…</Muted>}
        {data && !isError ? <p className="text-sm text-muted-foreground">To change these details, contact your adviser.</p> : null}
      </CardContent>
    </Card>
  );
}

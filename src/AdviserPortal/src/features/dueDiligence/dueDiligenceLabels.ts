import type { StatusTone } from "@/components/portal";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-due-diligence "Words and tones": the word and the tone of each state of a due diligence record. */
export type StateWord = { word: string; tone: StatusTone };

/** The status of a record, or of its current submission: `None`, `InPreparation`, `Submitted`, `Declined`, `Approved`. */
export function recordStatus(status: string): StateWord {
  switch (status) {
    case "None":
      return { word: "No record", tone: "neutral" };
    case "InPreparation":
      return { word: "In preparation", tone: "neutral" };
    case "Submitted":
      return { word: "Waiting for a decision", tone: "attention" };
    case "Declined":
      return { word: "Declined", tone: "failed" };
    case "Approved":
      return { word: "Approved", tone: "done" };
    case "Discarded":
      return { word: "Discarded", tone: "neutral" };
    default:
      return { word: status, tone: "neutral" };
  }
}

/** The `change` of a record beside an approval: `InPreparation`, `Submitted` or `Declined`. */
export function changeStatus(change: string): StateWord {
  switch (change) {
    case "InPreparation":
      return { word: "Change in preparation", tone: "neutral" };
    case "Submitted":
      return { word: "Change waiting for a decision", tone: "attention" };
    case "Declined":
      return { word: "Change declined", tone: "failed" };
    default:
      return { word: change, tone: "neutral" };
  }
}

/** The mark of a Customer with a restriction in force. */
export const restrictedWord: StateWord = { word: "Restricted", tone: "attention" };

/** The choices of the filter Due diligence of the Customers list, by the name the address and the API take. */
export const dueDiligenceFilters: { value: string; label: string }[] = [
  { value: "None", label: "No record" },
  { value: "InPreparation", label: "In preparation" },
  { value: "Submitted", label: "Waiting for a decision" },
  { value: "Declined", label: "Declined" },
  { value: "Approved", label: "Approved" },
];

/** The statuses of a record for which no Custodial account can be opened (the filter Not approved). */
export const notApprovedStatuses = "None,InPreparation,Submitted,Declined";

/** The local day of an instant. */
export function localDay(iso: string): string {
  return formatInstant(iso).slice(0, 10);
}

/** The items `missing` names. */
export function missingLabel(name: string): string {
  switch (name) {
    case "FamilyName":
      return "Family name";
    case "DateOfBirth":
      return "Date of birth";
    case "Address":
      return "Address";
    case "Purpose":
      return "Purpose of the relationship";
    default:
      return name;
  }
}

/** The particulars `unverified` names. */
export function unverifiedLabel(name: string): string {
  switch (name) {
    case "Name":
      return "Name";
    case "DateOfBirth":
      return "Date of birth";
    default:
      return name;
  }
}

/** The types of an identity document, in the order of the select of the form. */
export const documentTypes: { value: string; label: string }[] = [
  { value: "Passport", label: "Passport" },
  { value: "TravelDocument", label: "Travel document" },
  { value: "NationalIdentityCard", label: "National identity card" },
  { value: "DriverLicence", label: "Driver licence" },
  { value: "FirearmsLicence", label: "Firearms licence" },
  { value: "BirthCertificate", label: "Birth certificate" },
  { value: "CitizenshipCertificate", label: "Citizenship certificate" },
  { value: "PhotoCard", label: "Photo card" },
  { value: "BankDocument", label: "Bank document" },
  { value: "GovernmentDocument", label: "Government document" },
  { value: "Other", label: "Other" },
];

export function documentTypeLabel(type: string): string {
  return documentTypes.find((item) => item.value === type)?.label ?? type;
}

/** The methods of a verification. */
export const verificationMethods: { value: string; label: string }[] = [
  { value: "InPerson", label: "In person" },
  { value: "CertifiedCopy", label: "Certified copy" },
  { value: "Electronic", label: "Electronic check" },
  { value: "Other", label: "Other" },
];

export function methodLabel(method: string): string {
  return verificationMethods.find((item) => item.value === method)?.label ?? method;
}

/** The level of due diligence. */
export function levelLabel(level: string): string {
  return level === "Standard" ? "Standard due diligence" : level;
}

/** A risk rating: its name, with the band in brackets when the two differ without regard to case. */
export function riskRatingLabel(rating: { name: string; band: string }): string {
  return rating.name.toLowerCase() === rating.band.toLowerCase() ? rating.name : `${rating.name} (${rating.band})`;
}

/** The kind of a file of a copy. */
export function fileKindLabel(contentType: string): string {
  switch (contentType) {
    case "image/jpeg":
      return "JPEG image";
    case "image/png":
      return "PNG image";
    case "application/pdf":
      return "PDF";
    default:
      return contentType;
  }
}

/** A legal name: the first name, the middle names and the family name, leaving out what is null. */
export function legalName(person: { firstName: string | null; middleNames: string | null; familyName: string | null }): string {
  return [person.firstName, person.middleNames, person.familyName].filter((part) => part).join(" ");
}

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
    case "SourceOfWealth":
      return "Source of wealth";
    case "SourceOfFunds":
      return "Source of funds";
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
    case "Address":
      return "Address";
    case "SourceOfWealth":
      return "Source of wealth";
    case "SourceOfFunds":
      return "Source of funds";
    default:
      return name;
  }
}

/** The types of an identity document, the group `Identity`, in the order of the select of the form. */
export const identityDocumentTypes: { value: string; label: string }[] = [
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

/**
 * The types of a supporting document, the group `Supporting` (due-diligence-enhanced R20), in the order of the select,
 * each with the sentence the form shows for it. The list says what a document is, not what it is enough for.
 */
export const supportingDocumentTypes: { value: string; label: string; sentence: string }[] = [
  { value: "InvestmentStatement", label: "Investment statement", sentence: "A statement of an investment, a superannuation or a KiwiSaver account." },
  { value: "IncomeDocument", label: "Income document", sentence: "A payslip, a confirmation of a salary, or a statement of earnings of a tax authority." },
  { value: "FinancialAccounts", label: "Financial accounts", sentence: "The financial statements of a business." },
  {
    value: "SaleAgreement",
    label: "Sale agreement",
    sentence: "An agreement for the sale of a property, a business or shares, or its settlement statement.",
  },
  { value: "EstateDocument", label: "Estate document", sentence: "A grant of probate, letters of administration, or a will." },
  { value: "ProfessionalLetter", label: "Professional letter", sentence: "A letter of a lawyer, an accountant or another agent of the person." },
  { value: "UtilityDocument", label: "Utility document", sentence: "A bill or a letter of a utility, a council or a landlord." },
];

/** The word of a type of either group; one it does not know is printed by its name. */
export function documentTypeLabel(type: string): string {
  return [...identityDocumentTypes, ...supportingDocumentTypes].find((item) => item.value === type)?.label ?? type;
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

/** The level of due diligence (adviser-portal-due-diligence-enhanced "Words"). */
export function levelLabel(level: string): string {
  switch (level) {
    case "Standard":
      return "Standard due diligence";
    case "Enhanced":
      return "Enhanced due diligence";
    default:
      return level;
  }
}

/**
 * The circumstances of the enhanced level, in the order of the form: the words of due-diligence-enhanced R7, cut short
 * and with no section number (adviser-portal-due-diligence-enhanced point 5).
 */
export const circumstances: { value: string; label: string }[] = [
  { value: "HighRiskCountry", label: "A non-resident from a country with insufficient anti-money laundering measures" },
  { value: "PoliticallyExposedPerson", label: "A politically exposed person" },
  { value: "UnusualTransactions", label: "A complex or unusually large transaction, or an unusual pattern of transactions" },
  { value: "AssessedRisk", label: "The level of risk, as your firm assessed it" },
];

export function circumstanceLabel(name: string): string {
  return circumstances.find((item) => item.value === name)?.label ?? name;
}

/** What the firm examines at the enhanced level, in the order of the form. */
export const examinedSources: { value: string; label: string }[] = [
  { value: "SourceOfWealth", label: "Source of wealth" },
  { value: "SourceOfFunds", label: "Source of funds" },
];

export function examinedLabel(name: string): string {
  return examinedSources.find((item) => item.value === name)?.label ?? name;
}

/** An indicator: a fact the platform holds, not a decision. One it does not know is printed by its name. */
export function indicatorLabel(name: string): string {
  switch (name) {
    case "AddressOverseas":
      return "The address is outside New Zealand";
    case "TaxResidencyOverseas":
      return "The tax profile says tax residency overseas";
    case "HighRiskRating":
      return "The approved record has a risk rating of the band High";
    // adviser-portal-due-diligence-screening "Words and tones" (due-diligence-screening R38).
    case "PoliticallyExposedPersonMatch":
      return "A hit as a politically exposed person is marked as a match";
    case "SanctionsMatch":
      return "A hit on a sanctions list is marked as a match";
    default:
      return name;
  }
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

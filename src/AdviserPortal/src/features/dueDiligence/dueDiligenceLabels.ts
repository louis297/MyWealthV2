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
    // adviser-portal-due-diligence-entities "Words": the record of a company or a trust.
    case "LegalName":
      return "Legal name";
    case "LegalForm":
      return "Legal form";
    case "Country":
      return "Country";
    case "RegistrationNumber":
      return "Registration number";
    case "Structure":
      return "Ownership and control structure";
    case "Trustee":
      return "A trustee";
    case "BeneficialOwner":
      return "A beneficial owner";
    case "Beneficiaries":
      return "The beneficiaries, named or by class";
    case "LoginHolder":
      return "The person who holds the login";
    case "Circumstance":
      return "The circumstance that the kind of holder asks for";
    case "RelatedParty":
      return "Something of a related party";
    default:
      return name;
  }
}

/** The items `missing` of a related party names (due-diligence-entities R24). */
export function partyMissingLabel(name: string): string {
  switch (name) {
    case "FamilyName":
      return "Family name";
    case "LegalName":
      return "Legal name";
    case "DateOfBirth":
      return "Date of birth";
    case "Address":
      return "Address";
    case "Authority":
      return "Authority to act";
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
    case "Structure":
      return "Structure";
    case "Authority":
      return "Authority to act";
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

/**
 * The types of an entity document, the group `Entity` (due-diligence-entities R28), in the order of the select, each with
 * the sentence the form shows for it.
 */
export const entityDocumentTypes: { value: string; label: string; sentence: string }[] = [
  { value: "TrustDeed", label: "Trust deed", sentence: "A trust deed, or a deed of appointment, retirement or variation." },
  {
    value: "RegisterExtract",
    label: "Register extract",
    sentence: "A certificate or an extract of a register of companies or of another public register.",
  },
  { value: "Constitution", label: "Constitution", sentence: "The constitution of a company, a shareholders' agreement or the like." },
  {
    value: "OwnershipDocument",
    label: "Ownership document",
    sentence: "A share register, a structure chart, or a written statement about the owners, the controllers or the nominees.",
  },
  {
    value: "AuthorityDocument",
    label: "Authority document",
    sentence: "A power of attorney, a resolution, an authority to act form or a court order.",
  },
];

/** The word of a type of any group; one it does not know is printed by its name. */
export function documentTypeLabel(type: string): string {
  return [...identityDocumentTypes, ...supportingDocumentTypes, ...entityDocumentTypes].find((item) => item.value === type)?.label ?? type;
}

/** The methods of a verification. */
export const verificationMethods: { value: string; label: string }[] = [
  { value: "InPerson", label: "In person" },
  { value: "CertifiedCopy", label: "Certified copy" },
  { value: "Electronic", label: "Electronic check" },
  { value: "Other", label: "Other" },
  // adviser-portal-due-diligence-reliance point 2: the method `Reliance` reads as what happened.
  { value: "Reliance", label: "Another firm verified" },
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

/** The two circumstances of a company or a trust (due-diligence-entities R25), in the order of the form. */
export const personalAssetVehicle = { value: "PersonalAssetVehicle", label: "A trust or another vehicle for holding personal assets" };
export const nomineeArrangement = {
  value: "NomineeArrangement",
  label: "A company with a nominee shareholder, shares in bearer form, or a nominee director",
};

/** The circumstances a kind of holder may have, in the order of the form: four, five for a trust, six for a company. */
export function circumstancesOf(holderKind: string | null): { value: string; label: string }[] {
  switch (holderKind) {
    case "Trust":
      return [...circumstances, personalAssetVehicle];
    case "Company":
      return [...circumstances, personalAssetVehicle, nomineeArrangement];
    default:
      return circumstances;
  }
}

export function circumstanceLabel(name: string): string {
  return [...circumstances, personalAssetVehicle, nomineeArrangement].find((item) => item.value === name)?.label ?? name;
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

/** The kinds of holder, in the order of the select (due-diligence-entities R4). */
export const holderKinds: { value: string; label: string }[] = [
  { value: "Individual", label: "Individual" },
  { value: "Company", label: "Company" },
  { value: "Trust", label: "Trust" },
];

export function holderKindLabel(kind: string): string {
  return holderKinds.find((item) => item.value === kind)?.label ?? kind;
}

/** The kind of a party, `Person` or `Entity`. */
export function partyKindLabel(kind: string): string {
  switch (kind) {
    case "Person":
      return "Person";
    case "Entity":
      return "Entity";
    default:
      return kind;
  }
}

/** The positions of a related party for each kind of holder, in the order of the form (due-diligence-entities R16). */
export const positionsByKind: Record<string, { value: string; label: string }[]> = {
  Trust: [
    { value: "Trustee", label: "Trustee" },
    { value: "Settlor", label: "Settlor" },
    { value: "Protector", label: "Protector" },
    { value: "Beneficiary", label: "Beneficiary" },
  ],
  Company: [
    { value: "Director", label: "Director" },
    { value: "Shareholder", label: "Shareholder" },
    { value: "NomineeDirector", label: "Nominee director" },
    { value: "NomineeShareholder", label: "Nominee shareholder" },
  ],
};

export function positionLabel(name: string): string {
  return [...positionsByKind.Trust, ...positionsByKind.Company].find((item) => item.value === name)?.label ?? name;
}

/** The basis of a beneficial owner (due-diligence-entities R17). */
export function beneficialOwnerLabel(basis: string): string {
  switch (basis) {
    case "Ownership":
      return "Beneficial owner, by ownership of more than 25 %";
    case "Control":
      return "Beneficial owner, by effective control";
    default:
      return basis;
  }
}

/** Whether a party is under due diligence (due-diligence-entities R21); "Named only" has no tone. */
export function underDueDiligenceLabel(under: boolean): string {
  return under ? "Under due diligence" : "Named only";
}

/** What a related party is to the Customer, one line each, in the order of the "Words" table. */
export function standingLines(party: {
  positions?: string[];
  beneficialOwner?: string[] | null;
  actsOnBehalf?: boolean;
  holdsLogin?: boolean;
}): string[] {
  return [
    ...(party.positions ?? []).map(positionLabel),
    ...(party.beneficialOwner ?? []).map(beneficialOwnerLabel),
    ...(party.actsOnBehalf ? ["Acts on behalf of the customer"] : []),
    ...(party.holdsLogin ? ["Holds the customer's login"] : []),
  ];
}

/**
 * The name of a party (adviser-portal-due-diligence-entities "Words"): the legal name of a person, the legal name of an
 * entity, or "Not named yet" when neither holds anything.
 */
export function partyName(party: {
  person?: { firstName: string | null; middleNames: string | null; familyName: string | null };
  entity?: { legalName: string | null };
}): string {
  const name = party.person ? legalName(party.person) : (party.entity?.legalName ?? "");
  return name === "" ? "Not named yet" : name;
}

/** adviser-portal-due-diligence-identity-checks "Words": the status of an identity check, as text and not a badge. */
export function checkStatusLabel(status: string): string {
  switch (status) {
    case "Pending":
      return "Waiting for an answer";
    case "Answered":
      return "Answered";
    case "Cancelled":
      return "Cancelled";
    default:
      return status;
  }
}

/** The three words of a result (R25): plain text in one weight, with no tone. */
export function resultWord(value: string): string {
  switch (value) {
    case "Matched":
      return "Matched";
    case "NotMatched":
      return "Not matched";
    case "NotChecked":
      return "Not checked";
    default:
      return value;
  }
}

/** The mechanisms of a link (R27), each with the sentence of the form of a verification. */
export const linkMechanisms: { value: string; label: string; sentence: string }[] = [
  {
    value: "Biometric",
    label: "A comparison of the face with the document",
    sentence:
      "The person's face was compared with the photograph of their document, with a test that a live person was present, by a provider or a tool outside this platform.",
  },
  {
    value: "FirstPayment",
    label: "A first payment from a bank account in the person's name",
    sentence:
      "The first deposit into the customer's account will come from a bank account in the person's name. You complete this link later, by naming the deposit.",
  },
  {
    value: "InPersonVisit",
    label: "A visit in person with the original document",
    sentence: "The person visits your firm and shows the original document.",
  },
  { value: "Other", label: "Something else", sentence: "Anything else your firm's programme names. Say what in the note." },
];

export function mechanismLabel(mechanism: string): string {
  return linkMechanisms.find((item) => item.value === mechanism)?.label ?? mechanism;
}

/** R30: beside every "Open" of a link. */
export const openLinkStopsNothing = "An open link stops nothing.";

/** adviser-portal-due-diligence-file "Words and tones": a statement of the firm; nothing waits for anyone. */
export const relationshipEndedWord: StateWord = { word: "Relationship ended", tone: "neutral" };

/** The line of the header of the customer page, and the start of the sentence of the section (DF1, DF2). */
export function relationshipEndedLine(relationship: { endedOn: string; keepUntil: string }): string {
  return `The business relationship ended on ${relationship.endedOn}. Records kept until ${relationship.keepUntil}.`;
}

/** Today's date of the browser, the day a date input of a form opens on (adviser-portal-due-diligence-reliance). */
export function todayOfBrowser() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
}

import { configureStore } from "@reduxjs/toolkit";
import { render } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider, type RouteObject } from "react-router";
import { vi } from "vitest";
import { CustomerDetailPage } from "@/features/customers/CustomerDetailPage";
import { customerPageRoutes } from "@/features/customers/customerPageRoutes";
import type {
  Decision,
  DueDiligenceRecord,
  Entity,
  Party,
  RecordReview,
  Evidence,
  IdentityCheck,
  IdentityDocument,
  Restriction,
  Submission,
  SubmissionItem,
  Verification,
} from "@/features/dueDiligence/dueDiligenceApi";
import type { RelianceArrangement } from "@/features/reliance/relianceApi";
import type { NoUpdateDecision, ReviewRead, ReviewReason } from "@/features/review/reviewApi";
import type { ScreeningHit, ScreeningItem, ScreeningParty, ScreeningRead } from "@/features/screening/screeningApi";
import { sessionSlice, setCurrentUser, setTenant, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import type { Tenant } from "@/shared/types/tenant";
import { currencies, feeUser, json, type Handler } from "@/test/fees";

// adviser-portal-due-diligence "Tests": the bodies of due-diligence-decision §8.1 and due-diligence-evidence §8.1;
// adviser-portal-due-diligence-enhanced "Tests": those of due-diligence-enhanced §8.1;
// adviser-portal-due-diligence-screening "Tests": those of due-diligence-screening §8.1;
// adviser-portal-due-diligence-review "Tests": those of due-diligence-review §8.1.

export const customerId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
export const partyId = "0b9f0000-0000-0000-0000-000000008d90";
export const passportId = "d0c00000-0000-0000-0000-000000000001";
export const licenceId = "d0c00000-0000-0000-0000-000000000002";
export const verificationId = "7e700000-0000-0000-0000-000000000001";
export const copyId = "f1100000-0000-0000-0000-000000000001";
export const saleAgreementId = "d0c00000-0000-0000-0000-000000000003";
export const addressVerificationId = "7e700000-0000-0000-0000-000000000002";
export const sourceVerificationId = "7e700000-0000-0000-0000-000000000003";

export const alex = { id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", name: "Alex Adviser" };
export const taylor = { id: "11111111-1111-1111-1111-111111111111", name: "Taylor Admin" };
export const morgan = { id: "33333333-3333-3333-3333-333333333333", name: "Morgan Admin" };

/** Taylor, a TenantAdmin who submitted nothing. */
export function admin(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return feeUser({ id: taylor.id, name: taylor.name, ...overrides });
}

/** Alex, the Adviser of the Customer. */
export function adviserMe(): CurrentUser {
  return feeUser({ id: alex.id, name: alex.name, role: "adviser" });
}

export const customer = {
  id: customerId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  adviserId: alex.id,
  name: "Jordan Lee",
  email: "jordan@north.example",
  status: "active",
  rowVersion: "AAAA",
  created: "2026-09-14T00:00:00+00:00",
  dueDiligence: { status: "InPreparation", change: null as string | null, since: "2026-12-16T01:00:00Z" as string | null, reviewDue: false },
  restricted: false,
};

export const person = {
  firstName: "Jordan",
  middleNames: "Mere",
  familyName: "Lee",
  dateOfBirth: "1984-03-17",
  address: { lines: ["12 Kelburn Parade", "Kelburn", "Wellington 6012"], country: "NZ", countryName: "New Zealand" },
};

export const relationship = {
  purpose: "Savings for retirement in a managed portfolio.",
  sourceOfFunds: "Salary as a nurse.",
  expectedDeposits: { amount: 60000, currency: "NZD" },
  expectedActivity: "Monthly deposits and a rebalance each quarter.",
  sourceOfWealth: null as string | null,
};

/** A record in preparation with nothing missing and nothing unverified. */
export function record(overrides: Partial<DueDiligenceRecord> = {}): DueDiligenceRecord {
  return {
    holderKind: "Individual",
    level: "Standard",
    enhanced: null,
    indicators: [],
    screening: { state: "NotAsked", approvalWaits: true },
    review: null,
    parties: [{ id: partyId, kind: "Person", role: "Customer", person, unverified: [] }],
    relationship,
    missing: [],
    status: "InPreparation",
    change: null,
    since: "2026-12-16T01:00:00Z",
    ready: true,
    submission: { number: 1, status: "InPreparation", submittedBy: null, submittedAt: null, returned: null, decision: null },
    approved: null,
    updatedBy: alex,
    updatedAt: "2026-12-16T02:10:00Z",
    rowVersion: "AAAAAAAAB9E=",
    ...overrides,
  };
}

export const noRecord: DueDiligenceRecord = {
  holderKind: null,
  level: "Standard",
  enhanced: null,
  indicators: [],
  screening: { state: "NotAsked", approvalWaits: true },
  review: null,
  parties: [],
  relationship: { purpose: null, sourceOfFunds: null, expectedDeposits: null, expectedActivity: null, sourceOfWealth: null },
  missing: ["FamilyName", "DateOfBirth", "Address", "Purpose"],
  status: "None",
  change: null,
  since: null,
  ready: false,
  submission: null,
  approved: null,
  updatedBy: null,
  updatedAt: null,
  rowVersion: null,
};

/** due-diligence-enhanced §8.1: the enhanced part, the two sources and an address abroad. */
export const enhancedPart = {
  circumstances: ["AssessedRisk"],
  reason: "Non-resident, and a first deposit of about NZD 1.5 million from the sale of a business.",
  examines: ["SourceOfWealth", "SourceOfFunds"],
};
export const sourceOfWealth = "Founded and ran a freight business for twenty years and sold it in 2026. Owns a home in Sydney.";
export const sourceOfFunds = "Proceeds of the sale of Tan Freight Pty Ltd in March 2026, held in the Customer's own bank account.";
export const sydney = { lines: ["12 Example Street", "Sydney NSW 2000"], country: "AU", countryName: "Australia" };
export const enhancedPerson = { ...person, address: sydney };
export const enhancedRelationship = { ...relationship, sourceOfFunds, sourceOfWealth };

/** A record at the enhanced level, not ready: the address and both sources are not verified (§1.1 step 2). */
export function enhancedRecord(overrides: Partial<DueDiligenceRecord> = {}): DueDiligenceRecord {
  return record({
    level: "Enhanced",
    enhanced: enhancedPart,
    indicators: ["AddressOverseas", "TaxResidencyOverseas"],
    parties: [
      { id: partyId, kind: "Person", role: "Customer", person: enhancedPerson, unverified: ["Address", "SourceOfWealth", "SourceOfFunds"] },
    ],
    relationship: enhancedRelationship,
    ready: false,
    ...overrides,
  });
}

// adviser-portal-due-diligence-entities "Tests": the staff item of due-diligence-entities §8.1, with Jamie's entry.
export const trustPartyId = "5d0c1f6e-2a47-4e0b-9b1f-6f3a8c2d7e10";
export const robinId = "a1e4b7c9-3f52-4d68-8c0a-9e2b5d7f1a34";
export const jamieId = "b2f5c8d0-4a63-4e79-9d1b-0f3c6e8a2b45";
export const trusteeCompanyId = "c7f2a9d1-6b38-4c5e-a4d2-1b8e6f3c9d57";
export const karori = { lines: ["18 Example Road", "Karori", "Wellington 6012"], country: "NZ", countryName: "New Zealand" };
export const trustStructure =
  "Three trustees, who decide together. Robin and Jamie Harper may appoint and remove trustees. No protector.";

export const trustEntity: Entity = {
  legalName: "Harper Family Trust",
  legalForm: "Discretionary family trust",
  country: "NZ",
  countryName: "New Zealand",
  registrationNumber: null,
  formedOn: "2015-06-02",
  address: karori,
  structure: trustStructure,
  beneficiaryClasses: "The children and grandchildren of Robin and Jamie Harper.",
  charitableObjects: null,
};

export const robin: Party = {
  id: robinId,
  kind: "Person",
  role: "Related",
  person: { firstName: "Robin", middleNames: null, familyName: "Harper", dateOfBirth: "1971-09-04", address: karori },
  positions: ["Trustee", "Settlor"],
  beneficialOwner: ["Control"],
  actsOnBehalf: true,
  authority: "Trustee under the deed. Gives instructions for the trust with one other trustee.",
  holdsLogin: true,
  note: null,
  underDueDiligence: true,
  missing: [],
  unverified: ["Name", "DateOfBirth", "Authority"],
};

export const jamie: Party = {
  ...robin,
  id: jamieId,
  person: { firstName: "Jamie", middleNames: null, familyName: "Harper", dateOfBirth: "1973-01-20", address: karori },
  actsOnBehalf: false,
  authority: null,
  holdsLogin: false,
  unverified: ["Name", "DateOfBirth"],
};

export const trusteeCompany: Party = {
  id: trusteeCompanyId,
  kind: "Entity",
  role: "Related",
  entity: {
    legalName: "Example Trustees (2015) Limited",
    legalForm: null,
    country: null,
    countryName: null,
    registrationNumber: null,
    formedOn: null,
    address: null,
    structure: null,
  },
  positions: ["Trustee"],
  beneficialOwner: null,
  actsOnBehalf: false,
  authority: null,
  holdsLogin: false,
  note: "Independent trustee, a company of the trust's lawyers. Acts on the direction of the other two.",
  underDueDiligence: false,
  missing: [],
  unverified: [],
};

export const trustEnhanced = {
  circumstances: ["PersonalAssetVehicle"],
  reason: "The customer is a trust.",
  examines: ["SourceOfWealth"],
  riskMitigated:
    "A family trust of two New Zealand residents with one asset sold through a law firm. The deed, the settlement statement and the identity of both settlors were seen. No verification of the address or of the source is needed for this risk.",
};

export const trustRelationship = {
  purpose: "Long-term investment of the trust fund in a managed portfolio.",
  sourceOfFunds: "Sale of a rental property the trust owned.",
  sourceOfWealth: "Settled by Robin and Jamie Harper from the sale of their business in 2014.",
  expectedDeposits: { amount: 400000, currency: "NZD" },
  expectedActivity: "One deposit, then little.",
};

/** The trust of due-diligence-entities §8.1 in preparation at the enhanced level, with its four parties. */
export function trustRecord(overrides: Partial<DueDiligenceRecord> = {}): DueDiligenceRecord {
  return record({
    holderKind: "Trust",
    level: "Enhanced",
    enhanced: trustEnhanced,
    parties: [
      { id: trustPartyId, kind: "Entity", role: "Customer", entity: trustEntity, underDueDiligence: true, unverified: ["Name", "Structure"] },
      robin,
      jamie,
      trusteeCompany,
    ],
    relationship: trustRelationship,
    missing: [],
    ready: false,
    ...overrides,
  });
}

/** Example Joinery Limited of due-diligence-entities §1.1, with Lee Carter as its one director. */
export const companyPartyId = "e0e0e0e0-0000-4000-8000-000000000001";
export const leeId = "e0e0e0e0-0000-4000-8000-000000000002";
export const lee: Party = {
  id: leeId,
  kind: "Person",
  role: "Related",
  person: { firstName: "Lee", middleNames: null, familyName: "Carter", dateOfBirth: "1980-02-03", address: null },
  positions: ["Director", "Shareholder"],
  beneficialOwner: ["Ownership", "Control"],
  actsOnBehalf: true,
  authority: "Sole director.",
  holdsLogin: true,
  note: null,
  underDueDiligence: true,
  missing: ["Address"],
  unverified: ["Name", "DateOfBirth", "Authority"],
};

export function companyRecord(overrides: Partial<DueDiligenceRecord> = {}): DueDiligenceRecord {
  return record({
    holderKind: "Company",
    parties: [
      {
        id: companyPartyId,
        kind: "Entity",
        role: "Customer",
        entity: {
          legalName: "Example Joinery Limited",
          legalForm: "New Zealand limited company",
          country: "NZ",
          countryName: "New Zealand",
          registrationNumber: "1234567",
          formedOn: "2010-04-01",
          address: { lines: ["4 Example Lane", "Petone", "Lower Hutt 5012"], country: "NZ", countryName: "New Zealand" },
          structure: "Lee Carter owns all the shares and is the one director.",
        },
        underDueDiligence: true,
        unverified: ["Name", "Structure"],
      },
      lee,
    ],
    missing: ["RelatedParty"],
    ready: false,
    ...overrides,
  });
}

export const submittedAt = "2026-12-16T03:00:00Z";
export const decidedAt = "2026-12-17T01:20:00Z";

/** An approval as a TenantAdmin reads it. */
export const approval: Decision = {
  outcome: "Approved",
  by: taylor,
  at: decidedAt,
  adviser: alex,
  level: "Standard",
  note: "Seen in person at the office.",
  riskRating: { name: "Low", band: "Low" },
  riskRatingReason: "New Zealand resident, salary earner, deposits as expected.",
};

/** The same approval as an Adviser reads it (due-diligence-decision R40). */
export const approvalForAdviser: Decision = {
  outcome: "Approved",
  by: taylor,
  at: decidedAt,
  adviser: alex,
  level: "Standard",
};

export const decline: Decision = {
  outcome: "Declined",
  by: taylor,
  at: decidedAt,
  adviser: alex,
  level: null,
  note: "The source of funds is not shown.",
};

export function submitted(overrides: Partial<DueDiligenceRecord> = {}): DueDiligenceRecord {
  return record({
    status: "Submitted",
    since: submittedAt,
    submission: { number: 1, status: "Submitted", submittedBy: alex, submittedAt, returned: null, decision: null },
    ...overrides,
  });
}

/** due-diligence-review §8.1: the review of a record that is due, as a TenantAdmin reads it on the morning of 4 May 2027. */
export function staffReview(overrides: Partial<RecordReview> = {}): RecordReview {
  return {
    due: true,
    dueSince: "2027-05-03T16:00:04Z",
    lastReviewedAt: "2027-02-03T02:15:00Z",
    reasons: ["TaxResidencyChanged"],
    nextReviewOn: null,
    ...overrides,
  };
}

/** The review of an approved record that is not due, as an Adviser reads it: no `nextReviewOn`. */
export const notDueForAdviser: RecordReview = { due: false, dueSince: null, lastReviewedAt: "2026-12-17T01:20:00Z", reasons: [] };

/** The review of the approval of `approved()`, as a TenantAdmin reads it: not due, next review in a year. */
export const notDue: RecordReview = { due: false, dueSince: null, lastReviewedAt: decidedAt, reasons: [], nextReviewOn: "2027-12-17" };

export function approved(decision: Decision = approval, review: RecordReview | null = notDue): DueDiligenceRecord {
  return record({
    review,
    status: "Approved",
    since: decidedAt,
    submission: { number: 1, status: "Approved", submittedBy: alex, submittedAt, returned: null, decision },
    approved: { number: 1, decision, evidenceWithdrawn: false },
  });
}

/** An approval of submission 1 with a change, submission 2, in `change`. */
export function approvedWithChange(change: string, decision: Decision = approval): DueDiligenceRecord {
  return record({
    status: "Approved",
    change,
    since: "2026-12-20T00:00:00Z",
    submission: {
      number: 2,
      status: change,
      submittedBy: change === "InPreparation" ? null : alex,
      submittedAt: change === "InPreparation" ? null : "2026-12-20T00:00:00Z",
      returned: null,
      decision: change === "Declined" ? { ...decline, at: "2026-12-21T00:00:00Z" } : null,
    },
    approved: { number: 1, decision, evidenceWithdrawn: false },
    review: notDue,
  });
}

export function declined(): DueDiligenceRecord {
  return record({
    status: "Declined",
    since: decidedAt,
    submission: { number: 1, status: "Declined", submittedBy: alex, submittedAt, returned: null, decision: decline },
  });
}

export function passport(overrides: Partial<IdentityDocument> = {}): IdentityDocument {
  return {
    id: passportId,
    type: "Passport",
    group: "Identity",
    description: null,
    issuingCountry: "NZ",
    issuingCountryName: "New Zealand",
    number: "*****4567",
    issueDate: "2020-05-01",
    expiryDate: "2030-05-01",
    expired: false,
    certification: null,
    inEvidence: true,
    sameNumber: { customers: [], elsewhere: false },
    copies: [
      {
        id: copyId,
        contentType: "image/jpeg",
        sizeBytes: 2483112,
        sha256: "a".repeat(64),
        uploadedBy: alex,
        uploadedAt: "2026-12-16T02:01:00Z",
      },
    ],
    recordedBy: alex,
    recordedAt: "2026-12-16T02:00:00Z",
    ...overrides,
  };
}

export function licence(overrides: Partial<IdentityDocument> = {}): IdentityDocument {
  return passport({
    id: licenceId,
    type: "DriverLicence",
    description: "Class 1",
    number: "****1234",
    issueDate: "2016-01-10",
    expiryDate: "2026-01-10",
    expired: true,
    certification: { certifierName: "Pat Lawyer", capacity: "Lawyer", certifiedOn: "2026-12-10" },
    inEvidence: false,
    sameNumber: { customers: [{ id: "99999999-9999-9999-9999-999999999999", name: "Morgan Reid" }], elsewhere: false },
    copies: [],
    recordedAt: "2026-12-16T02:30:00Z",
    ...overrides,
  });
}

export function verification(overrides: Partial<Verification> = {}): Verification {
  return {
    id: verificationId,
    method: "InPerson",
    verifies: ["Name", "DateOfBirth"],
    verified: {
      firstName: "Jordan",
      middleNames: "Mere",
      familyName: "Lee",
      dateOfBirth: "1984-03-17",
      address: null,
      sourceOfWealth: null,
      sourceOfFunds: null,
    },
    matchesParticulars: true,
    documents: [passportId],
    verifiedOn: "2026-12-16",
    source: null,
    sourceReference: null,
    note: null,
    verifiedBy: alex,
    recordedAt: "2026-12-16T02:05:00Z",
    withdrawn: null,
    ...overrides,
  };
}

/** A supporting document, due-diligence-enhanced §8.1. */
export function saleAgreement(overrides: Partial<IdentityDocument> = {}): IdentityDocument {
  return passport({
    id: saleAgreementId,
    type: "SaleAgreement",
    group: "Supporting",
    description: "Agreement for the sale of the shares of Tan Freight Pty Ltd, 3 March 2026",
    issuingCountry: "AU",
    issuingCountryName: "Australia",
    number: null,
    issueDate: "2026-03-03",
    expiryDate: null,
    expired: null,
    certification: { certifierName: "Alex Referee", capacity: "Solicitor", certifiedOn: "2026-12-10" },
    inEvidence: true,
    copies: [],
    recordedAt: "2026-12-16T02:08:00Z",
    ...overrides,
  });
}

const keptNothing = { firstName: null, middleNames: null, familyName: null, dateOfBirth: null, address: null, sourceOfWealth: null, sourceOfFunds: null };

/** A verification of the address, as it kept it. */
export function addressVerification(overrides: Partial<Verification> = {}): Verification {
  return verification({
    id: addressVerificationId,
    method: "CertifiedCopy",
    verifies: ["Address"],
    verified: { ...keptNothing, address: sydney },
    documents: [saleAgreementId],
    verifiedOn: "2026-12-16",
    recordedAt: "2026-12-16T02:09:00Z",
    ...overrides,
  });
}

/** A verification of both sources, due-diligence-enhanced §8.1. */
export function sourceVerification(overrides: Partial<Verification> = {}): Verification {
  return verification({
    id: sourceVerificationId,
    method: "CertifiedCopy",
    verifies: ["SourceOfWealth", "SourceOfFunds"],
    verified: { ...keptNothing, sourceOfWealth, sourceOfFunds },
    documents: [saleAgreementId],
    verifiedOn: "2026-12-16",
    note: "The agreement shows a sale to an unrelated buyer for AUD 2.1 million.",
    recordedAt: "2026-12-16T02:10:00Z",
    ...overrides,
  });
}

export const upload = {
  enabled: true,
  maxFileBytes: 10485760,
  contentTypes: ["image/jpeg", "image/png", "application/pdf"],
};

export function evidence(
  documents: IdentityDocument[] = [passport()],
  verifications: Verification[] = [verification()],
  unverified: string[] = [],
): Evidence {
  return {
    parties: [{ id: partyId, kind: "Person", role: "Customer", unverified, documents, verifications }],
    upload,
  };
}

export const noEvidence: Evidence = { parties: [], upload };

export const trustDeedId = "d0c00000-0000-0000-0000-000000000010";
export const robinPassportId = "d0c00000-0000-0000-0000-000000000011";
export const formerPartyId = "f0f00000-0000-0000-0000-000000000001";
export const entityVerificationId = "7e700000-0000-0000-0000-000000000010";

/** An entity document of the trust (due-diligence-entities R28). */
export function trustDeed(overrides: Partial<IdentityDocument> = {}): IdentityDocument {
  return passport({
    id: trustDeedId,
    type: "TrustDeed",
    group: "Entity",
    description: "Deed of the Harper Family Trust, 2 June 2015",
    issuingCountry: null,
    issuingCountryName: null,
    number: null,
    issueDate: "2015-06-02",
    expiryDate: null,
    expired: null,
    sameNumber: { customers: [], elsewhere: false },
    copies: [],
    inEvidence: true,
    recordedAt: "2027-02-01T21:40:00Z",
    ...overrides,
  });
}

/** A verification of the name and the structure of the trust, as it kept them. */
export function entityVerification(overrides: Partial<Verification> = {}): Verification {
  return verification({
    id: entityVerificationId,
    method: "CertifiedCopy",
    verifies: ["Name", "Structure"],
    verified: {
      ...keptNothing,
      legalName: "Harper Family Trust",
      registrationNumber: null,
      legalForm: "Discretionary family trust",
      country: "NZ",
      countryName: "New Zealand",
      formedOn: "2015-06-02",
      structure: trustStructure,
      authority: null,
    },
    documents: [trustDeedId],
    verifiedOn: "2027-02-01",
    note: "The deed names three trustees and gives Robin and Jamie the power to appoint.",
    recordedAt: "2027-02-01T21:45:00Z",
    ...overrides,
  });
}

/** The evidence of the trust's four parties: the deed of the trust and Robin's passport, and `former` after them. */
export function trustEvidence(
  customer: { documents?: IdentityDocument[]; verifications?: Verification[]; unverified?: string[] } = {},
  former: Evidence["parties"] = [],
): Evidence {
  return {
    parties: [
      {
        id: trustPartyId,
        kind: "Entity",
        role: "Customer",
        former: false,
        underDueDiligence: true,
        unverified: customer.unverified ?? ["Name", "Structure"],
        documents: customer.documents ?? [trustDeed()],
        verifications: customer.verifications ?? [],
      },
      {
        id: robinId,
        kind: "Person",
        role: "Related",
        former: false,
        underDueDiligence: true,
        unverified: ["Name", "DateOfBirth", "Authority"],
        documents: [passport({ id: robinPassportId, inEvidence: false })],
        verifications: [],
      },
      { id: jamieId, kind: "Person", role: "Related", former: false, underDueDiligence: true, unverified: ["Name", "DateOfBirth"], documents: [], verifications: [] },
      { id: trusteeCompanyId, kind: "Entity", role: "Related", former: false, underDueDiligence: false, unverified: [], documents: [], verifications: [] },
      ...former,
    ],
    upload,
  };
}

// adviser-portal-due-diligence-identity-checks "Tests": the check item of due-diligence-identity-checks §8.1, of Jordan Lee.
export const checkId = "c41a0000-0000-0000-0000-000000000001";
export const pendingCheckId = "c41a0000-0000-0000-0000-000000000002";
export const cancelledCheckId = "c41a0000-0000-0000-0000-000000000003";
export const staleCheckId = "c41a0000-0000-0000-0000-000000000004";
export const emptyCheckId = "c41a0000-0000-0000-0000-000000000005";

export const identityCheckProvider = { connection: "simulator", country: "NZ", countryName: "New Zealand" };

/** An answered check of the passport, with two results, that a verification rests on. */
export function identityCheck(overrides: Partial<IdentityCheck> = {}): IdentityCheck {
  return {
    id: checkId,
    status: "Answered",
    checked: { firstName: "Jordan", middleNames: "Mere", familyName: "Lee", dateOfBirth: "1984-03-17" },
    submission: 1,
    matchesParticulars: true,
    document: { id: passportId, type: "Passport", issuingCountry: "NZ", removed: false },
    consent: { givenOn: "2026-12-16", how: "Signed application form, section 4." },
    connection: "simulator",
    country: "NZ",
    countryName: "New Zealand",
    requestedBy: alex,
    requestedAt: "2026-12-16T02:10:00Z",
    attempts: 1,
    lastAttemptAt: "2026-12-16T02:10:40Z",
    lastFailure: null,
    answeredAt: "2026-12-16T02:10:41Z",
    reference: "5f0c-IC7",
    results: [
      { source: "Sample credit file", name: "Matched", dateOfBirth: "Matched", document: "NotChecked", detail: null },
      { source: "Sample passport register", name: "Matched", dateOfBirth: "NotMatched", document: "Matched", detail: "Sample data: a date of another year." },
    ],
    cancelled: null,
    inEvidence: true,
    ...overrides,
  };
}

/** A check with no document that waits, tried three times. */
export function pendingCheck(overrides: Partial<IdentityCheck> = {}): IdentityCheck {
  return identityCheck({
    id: pendingCheckId,
    status: "Pending",
    document: null,
    requestedBy: taylor,
    requestedAt: "2026-12-17T01:00:00Z",
    attempts: 3,
    lastAttemptAt: "2026-12-17T01:20:00Z",
    lastFailure: "Timeout",
    answeredAt: null,
    reference: null,
    results: [],
    inEvidence: false,
    ...overrides,
  });
}

/** A check that was tried twice and then cancelled by Taylor. */
export function cancelledCheck(overrides: Partial<IdentityCheck> = {}): IdentityCheck {
  return pendingCheck({
    id: cancelledCheckId,
    status: "Cancelled",
    attempts: 2,
    requestedAt: "2026-12-15T01:00:00Z",
    cancelled: { by: taylor, at: "2026-12-15T03:00:00Z" },
    ...overrides,
  });
}

export const electronicVerificationId = "7e700000-0000-0000-0000-000000000020";
export const receiptTransactionId = "7a000000-0000-0000-0000-000000000001";

/** An electronic verification of the name and the date of birth that rests on `identityCheck`, with an open link by
 * first payment (due-diligence-identity-checks §8.1, before step 7). */
export function electronicVerification(overrides: Partial<Verification> = {}): Verification {
  return verification({
    id: electronicVerificationId,
    method: "Electronic",
    documents: [],
    identityChecks: [checkId],
    link: {
      mechanism: "FirstPayment",
      note: "Jordan was told that the first deposit must come from a bank account in their own name.",
      open: true,
      completed: null,
    },
    recordedAt: "2026-12-16T02:20:00Z",
    ...overrides,
  });
}

/** The same link, completed by Alex with the receipt of the first deposit (§8.1, after step 7). */
export const completedFirstPayment = {
  mechanism: "FirstPayment",
  note: "Jordan was told that the first deposit must come from a bank account in their own name.",
  open: false,
  completed: {
    on: "2026-12-21",
    by: alex,
    at: "2026-12-22T00:15:00Z",
    note: null,
    receipt: { transaction: receiptTransactionId, valueDate: "2026-12-21", payerName: "LEE J M", payerAccount: "****7788" },
  },
};

/** The evidence of Jordan Lee with `checks`, and the firm's provider. */
export function checksEvidence(
  checks: IdentityCheck[],
  overrides: { documents?: IdentityDocument[]; verifications?: Verification[]; linkOpen?: boolean } = {},
  provider: Evidence["identityCheckProvider"] = identityCheckProvider,
): Evidence {
  return {
    parties: [
      {
        id: partyId,
        kind: "Person",
        role: "Customer",
        unverified: [],
        documents: overrides.documents ?? [passport()],
        verifications: overrides.verifications ?? [verification()],
        identityChecks: checks,
        linkOpen: overrides.linkOpen ?? false,
      },
    ],
    upload,
    identityCheckProvider: provider,
  };
}

export function submissionLine(overrides: Partial<Submission> = {}): Submission {
  return {
    number: 1,
    status: "Approved",
    submittedBy: alex,
    submittedAt,
    returned: null,
    decision: approval,
    discarded: null,
    level: "Standard",
    ...overrides,
  };
}

export function submissionItem(overrides: Partial<SubmissionItem> = {}): SubmissionItem {
  return {
    ...submissionLine(),
    parties: [{ id: partyId, kind: "Person", role: "Customer", person }],
    relationship,
    enhanced: null,
    restsOn: [verificationId],
    answers: [],
    ...overrides,
  };
}

export function restriction(overrides: Partial<Restriction> = {}): Restriction {
  return {
    id: "5e500000-0000-0000-0000-000000000001",
    reason: "The firm is looking at a deposit before it takes more money.",
    setBy: taylor,
    setAt: "2026-12-18T00:30:00Z",
    lifted: null,
    ...overrides,
  };
}

/** due-diligence-enhanced R33: the band High needs the enhanced level, as the starting list has it. */
export const riskRatings = [
  { name: "Low", band: "Low", requiresEnhanced: false },
  { name: "Medium", band: "Medium", requiresEnhanced: false },
  { name: "Family trust", band: "High", requiresEnhanced: true },
];

export const countries = [
  { code: "AU", name: "Australia" },
  { code: "NZ", name: "New Zealand" },
];

export const screeningId = "5c500000-0000-0000-0000-000000000001";
export const pendingScreeningId = "5c500000-0000-0000-0000-000000000002";
export const hitId = "41700000-0000-0000-0000-000000000001";
export const sanctionsHitId = "41700000-0000-0000-0000-000000000002";

/** The record's screening as a holder of the compliance permissions reads it (due-diligence-screening R41). */
export function holderScreening(overrides: Partial<DueDiligenceRecord["screening"]> = {}): DueDiligenceRecord["screening"] {
  return { state: "Answered", approvalWaits: true, screened: true, hitsToDecide: 0, matches: [], ...overrides };
}

/** An answered provider screening of Jordan Lee that covers the party, §8.1. */
export function screeningItem(overrides: Partial<ScreeningItem> = {}): ScreeningItem {
  return {
    id: screeningId,
    party: partyId,
    kind: "Provider",
    status: "Answered",
    trigger: "Submission",
    screened: { firstName: "Jordan", middleNames: "Mere", familyName: "Lee", dateOfBirth: "1984-03-17" },
    submission: 1,
    coversParticulars: true,
    connection: "simulator",
    requestedAt: "2026-12-16T03:00:00Z",
    requestedBy: null,
    attempts: 1,
    lastAttemptAt: "2026-12-16T03:00:40Z",
    lastFailure: null,
    answeredAt: "2026-12-16T03:00:41Z",
    reference: "5f0c-SC14",
    moreHits: false,
    searched: null,
    searchedOn: null,
    searchedBy: null,
    hits: [],
    ...overrides,
  };
}

/** A screening that waits for the provider, tried three times. */
export function pendingScreening(overrides: Partial<ScreeningItem> = {}): ScreeningItem {
  return screeningItem({
    id: pendingScreeningId,
    status: "Pending",
    trigger: "Request",
    requestedBy: taylor,
    requestedAt: "2026-12-17T01:00:00Z",
    attempts: 3,
    lastAttemptAt: "2026-12-17T01:20:00Z",
    lastFailure: "Timeout",
    answeredAt: null,
    reference: null,
    ...overrides,
  });
}

/** A hit of the provider, as a holder reads it, §8.1. */
export function hit(overrides: Partial<ScreeningHit> = {}): ScreeningHit {
  return {
    id: hitId,
    party: partyId,
    kind: "PoliticallyExposedPerson",
    source: "Provider",
    name: "Jordan Lee",
    dateOfBirth: "1961-05-02",
    country: "NZ",
    countryName: "New Zealand",
    listName: "Sample list of prominent public functions",
    detail: "Sample entry: a former deputy minister.",
    score: 40,
    status: "Open",
    firstSeenAt: "2026-12-16T03:00:41Z",
    lastSeenAt: "2026-12-16T03:00:41Z",
    inLatestAnswer: true,
    restriction: null,
    rowVersion: "AAAAAAAAC1E=",
    actions: [],
    ...overrides,
  };
}

/** A party of the screening read, screened by `screeningItem`. */
export function screeningParty(overrides: Partial<ScreeningParty> = {}): ScreeningParty {
  return { underDueDiligence: true, id: partyId, screened: true, covering: screeningItem(), pending: null, hits: [], ...overrides };
}

/** The screening read of a firm with the simulator as its provider, §8.1. */
export function screeningRead(overrides: Partial<ScreeningRead> = {}): ScreeningRead {
  return {
    provider: { connection: "simulator", country: "NZ", countryName: "New Zealand" },
    approvalWaits: true,
    repeatDays: 30,
    screened: true,
    parties: [screeningParty()],
    ...overrides,
  };
}

export const reasonId = "4ea50000-0000-0000-0000-000000000001";
export const handReasonId = "4ea50000-0000-0000-0000-000000000002";
export const decisionId = "dec10000-0000-0000-0000-000000000001";
export const bankAccountId = "ba000000-0000-0000-0000-000000000001";

/** due-diligence-review §8.1: an open reason of the kind TaxResidencyChanged, raised by the check against submission 1. */
export function reviewReason(overrides: Partial<ReviewReason> = {}): ReviewReason {
  return {
    id: reasonId,
    kind: "TaxResidencyChanged",
    status: "Open",
    raisedAt: "2027-05-03T16:00:04Z",
    raisedBy: null,
    note: null,
    submission: 1,
    detail: { from: "NewZealand", to: "Overseas" },
    answeredBy: null,
    closed: null,
    ...overrides,
  };
}

/** A reason Alex raised by hand. */
export function handReason(overrides: Partial<ReviewReason> = {}): ReviewReason {
  return reviewReason({
    id: handReasonId,
    kind: "RaisedByPerson",
    raisedAt: "2027-05-04T01:00:00Z",
    raisedBy: alex,
    note: "Sample data: an invented reason.",
    detail: null,
    ...overrides,
  });
}

/** The review read of §8.1, as a TenantAdmin reads it: approved submission 1, due for one reason. */
export function reviewRead(overrides: Partial<ReviewRead> = {}): ReviewRead {
  return {
    approved: 1,
    due: true,
    dueSince: "2027-05-03T16:00:04Z",
    lastReviewedAt: "2027-02-03T02:15:00Z",
    nextReviewOn: null,
    checkedAt: "2027-05-03T16:00:04Z",
    reasons: [reviewReason()],
    expiredDocuments: [],
    ...overrides,
  };
}

/** The review read of a record that is not approved (R35). */
export const notApprovedReview: ReviewRead = {
  approved: null,
  due: false,
  dueSince: null,
  lastReviewedAt: null,
  nextReviewOn: null,
  checkedAt: null,
  reasons: [],
  expiredDocuments: [],
};

/** §8.1: a no-update decision as a TenantAdmin reads it. */
export function noUpdateDecision(overrides: Partial<NoUpdateDecision> = {}): NoUpdateDecision {
  return {
    id: decisionId,
    by: taylor,
    at: "2028-12-18T01:10:00Z",
    submission: 1,
    reasons: [reasonId],
    note: "Scheduled review. Particulars confirmed with the customer by phone on 15 December; deposits as expected; rating stays.",
    ...overrides,
  };
}

/** What the stub API answers for the Customer; each read can be replaced. */
export type World = {
  customer: typeof customer;
  record: DueDiligenceRecord;
  evidence: Evidence;
  submissions: Submission[];
  items: SubmissionItem[];
  restrictions: Restriction[];
  screening: ScreeningRead;
  screenings: ScreeningItem[];
  /** The list of the firm's hits, `GET /screening-hits`. */
  firmHits: ScreeningHit[];
  /** The review read, `GET …/due-diligence/review`. */
  review: ReviewRead;
  /** The reasons of the record, `GET …/review/reasons`, filtered by `status` as the server does. */
  reasons: ReviewReason[];
  /** The no-update decisions of the record, `GET …/review/decisions`. */
  decisions: NoUpdateDecision[];
  /** The list of the firm's reasons, `GET /review-reasons`. */
  firmReasons: ReviewReason[];
  /** The arrangements of the firm, `GET /reliance-arrangements`, filtered by `direction` and `status` as the server does. */
  arrangements: RelianceArrangement[];
};

export function world(overrides: Partial<World> = {}): World {
  return {
    customer,
    record: record(),
    evidence: evidence(),
    submissions: [],
    items: [],
    restrictions: [],
    screening: screeningRead(),
    screenings: [],
    firmHits: [],
    review: reviewRead(),
    reasons: [],
    decisions: [],
    firmReasons: [],
    arrangements: [],
    ...overrides,
  };
}

function page<T>(items: T[]) {
  return json({ items, page: 1, pageSize: 20, totalCount: items.length });
}

/** The answers of the reads of "Calls" from `w`, for GET only. */
export function readsOf(w: World): Handler {
  const base = `/api/users/customers/${customerId}`;
  return (request) => {
    if (request.method !== "GET") {
      return undefined;
    }
    const path = new URL(request.url).pathname;
    if (path === base) {
      return json(w.customer);
    }
    if (path === `${base}/due-diligence`) {
      return json(w.record);
    }
    if (path === `${base}/due-diligence/evidence`) {
      return json(w.evidence);
    }
    if (path === `${base}/due-diligence/submissions`) {
      return page(w.submissions);
    }
    const number = path.match(/\/due-diligence\/submissions\/(\d+)$/)?.[1];
    if (number) {
      const item = w.items.find((candidate) => candidate.number === Number(number));
      return item ? json(item) : json({ status: 404, title: "Not Found" }, 404);
    }
    if (path === `${base}/restrictions`) {
      return page(w.restrictions);
    }
    if (path === `${base}/due-diligence/screening`) {
      return json(w.screening);
    }
    if (path === `${base}/due-diligence/screenings`) {
      return page(w.screenings);
    }
    if (path === "/api/screening-hits") {
      return page(w.firmHits);
    }
    if (path === "/api/reliance-arrangements") {
      const params = new URL(request.url).searchParams;
      const direction = params.get("direction");
      const status = params.get("status");
      return page(w.arrangements.filter((item) => (!direction || item.direction === direction) && (!status || item.status === status)));
    }
    if (path === `${base}/due-diligence/review`) {
      return json(w.review);
    }
    if (path === `${base}/due-diligence/review/reasons`) {
      const status = new URL(request.url).searchParams.get("status");
      return page(w.reasons.filter((item) => !status || item.status === status));
    }
    if (path === `${base}/due-diligence/review/decisions`) {
      return page(w.decisions);
    }
    if (path === "/api/review-reasons") {
      return page(w.firmReasons);
    }
    if (path === "/api/countries") {
      return json(countries);
    }
    if (path.startsWith("/api/accounts")) {
      return page([]);
    }
    return undefined;
  };
}

/** The customer page with its tabs and the pages under the tab Due diligence (customerPageRoutes). */
export const customerRoutes: RouteObject[] = [
  { path: "/customers", element: <p>customers list</p> },
  { path: "/customers/:id", element: <CustomerDetailPage />, children: customerPageRoutes },
  { path: "/customers/:id/edit", element: <p>edit customer</p> },
];

export const tenant: Tenant = {
  id: "22222222-2222-2222-2222-222222222222",
  name: "North Advisory",
  code: "north-advisory",
  reportingCurrency: "NZD",
  allowedCustodyModes: ["External", "Custodial"],
  clientMoneyCurrencies: ["NZD"],
  isActive: true,
  rowVersion: "AAAA",
  created: "2026-01-01T00:00:00Z",
  riskRatings,
  recordKeeping: { retentionYears: 5, reviewOverdueDays: 30 },
};

/**
 * Renders `routes` at `path` for `me` and the signed-in firm `signedInTenant`; `handler` answers each fetch, then
 * `GET /currencies`, else a 404. Every request is recorded.
 */
export function renderPortal(
  me: CurrentUser,
  routes: RouteObject[],
  path: string,
  handler: Handler,
  signedInTenant: Tenant | null = tenant,
) {
  const store = configureStore({
    reducer: { session: sessionSlice.reducer, [api.reducerPath]: api.reducer },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));
  store.dispatch(setTenant(signedInTenant));

  const requests: Request[] = [];
  vi.mocked(fetch).mockImplementation(async (input, init) => {
    const request = input instanceof Request ? input : new Request(new URL(String(input), location.origin), init);
    requests.push(request.clone());
    const answer = await handler(request);
    if (answer) {
      return answer;
    }
    if (request.url.includes("/currencies") && request.method === "GET") {
      return json(currencies);
    }
    return new Response("", { status: 404 });
  });

  const router = createMemoryRouter(routes, { initialEntries: [path] });
  const view = render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );
  return { router, requests, store, unmount: view.unmount };
}

/** Renders the customer page at `path` for `me`, with `w` answering the reads and `handler` anything before them. */
export function renderDueDiligence(me: CurrentUser, path: string, w: World = world(), handler: Handler = () => undefined) {
  const reads = readsOf(w);
  return renderPortal(me, customerRoutes, path, async (request) => (await handler(request)) ?? reads(request));
}

/** The paths, under /api, of the requests sent, with their methods. */
export function sent(requests: Request[]) {
  return requests.map((request) => `${request.method} ${new URL(request.url).pathname.replace(/^\/api/, "")}`);
}

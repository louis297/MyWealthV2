import type { RelianceRecords, Verification } from "@/features/dueDiligence/dueDiligenceApi";
import type { RelianceArrangement } from "@/features/reliance/relianceApi";
import { alex, passportId, taylor, verification } from "@/test/dueDiligence";

// adviser-portal-due-diligence-reliance "Tests": the bodies of due-diligence-reliance §8.1. No seed holds an
// arrangement (due-diligence-reliance §9.1), so every page is answered from these.

export const kauriId = "5e7a0000-0000-0000-0000-000000000001";
export const harbourId = "9c1b0000-0000-0000-0000-000000000002";
export const onboardingId = "5e7a0000-0000-0000-0000-000000000003";

/** An inward arrangement in force with a reporting entity, in use for 40 verifications, 2 of them awaiting records. */
export function kauri(overrides: Partial<RelianceArrangement> = {}): RelianceArrangement {
  return {
    id: kauriId,
    direction: "Inward",
    basis: "ReportingEntity",
    firmName: "Kauri Wealth Limited",
    country: "NZ",
    countryName: "New Zealand",
    registration: "FSP000000",
    agreedOn: "2027-03-01",
    note: "Read their programme and their last audit report.",
    status: "InForce",
    createdBy: taylor,
    createdAt: "2027-03-01T22:10:00Z",
    ended: null,
    verificationsInForce: 40,
    recordsAwaited: 2,
    filesMade: 0,
    rowVersion: "AAAAAAAAB9E=",
    ...overrides,
  };
}

/** An outward arrangement in force with a member of the same business group, with 1 file made. */
export function harbour(overrides: Partial<RelianceArrangement> = {}): RelianceArrangement {
  return {
    id: harbourId,
    direction: "Outward",
    basis: "BusinessGroupMember",
    firmName: "Harbour Trustees Limited",
    country: "NZ",
    countryName: "New Zealand",
    registration: null,
    agreedOn: "2027-04-01",
    note: null,
    status: "InForce",
    createdBy: taylor,
    createdAt: "2027-04-01T22:10:00Z",
    ended: null,
    verificationsInForce: 0,
    recordsAwaited: 0,
    filesMade: 1,
    rowVersion: "AAAAAAAAB9F=",
    ...overrides,
  };
}

/** An inward arrangement with an agent, ended. */
export function endedOnboarding(overrides: Partial<RelianceArrangement> = {}): RelianceArrangement {
  return {
    id: onboardingId,
    direction: "Inward",
    basis: "Agent",
    firmName: "Example Onboarding Services Limited",
    country: "AU",
    countryName: "Australia",
    registration: null,
    agreedOn: "2027-02-01",
    note: "Service agreement of 1 February 2027.",
    status: "Ended",
    createdBy: taylor,
    createdAt: "2027-02-01T22:10:00Z",
    ended: { on: "2027-09-30", by: taylor, at: "2027-10-01T01:02:00Z", note: "The service agreement ended." },
    verificationsInForce: 3,
    recordsAwaited: 0,
    filesMade: 0,
    rowVersion: "AAAAAAAAB9G=",
    ...overrides,
  };
}

export const relianceVerificationId = "7e700000-0000-0000-0000-000000000040";

/** The records of a verification by reliance in the state `state`, due-diligence-reliance §8.1. */
export function relianceRecords(state: "NotRequested" | "Requested" | "Received", overrides: Partial<RelianceRecords> = {}): RelianceRecords {
  return {
    state,
    requestedOn: state === "NotRequested" ? null : "2027-03-10",
    requestedBy: state === "NotRequested" ? null : alex,
    receivedOn: state === "Received" ? "2027-03-12" : null,
    receivedBy: state === "Received" ? alex : null,
    note: state === "Received" ? "The report and a copy of the passport came by secure email." : null,
    documents: state === "Received" ? [passportId] : [],
    ...overrides,
  };
}

/** A verification by reliance on Kauri Wealth Limited, with no document, whose records are in `state`. */
export function relianceVerification(
  state: "NotRequested" | "Requested" | "Received" = "NotRequested",
  overrides: Partial<Verification> = {},
  ended: string | null = null,
): Verification {
  return verification({
    id: relianceVerificationId,
    method: "Reliance",
    documents: state === "Received" ? [passportId] : [],
    verifiedOn: "2027-03-08",
    sourceReference: "KW-004417",
    reliance: {
      arrangement: { id: kauriId, firmName: "Kauri Wealth Limited", basis: "ReportingEntity", ended },
      records: relianceRecords(state),
    },
    ...overrides,
  });
}

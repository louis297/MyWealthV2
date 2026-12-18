import type { RelianceArrangement } from "@/features/reliance/relianceApi";
import { taylor } from "@/test/dueDiligence";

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

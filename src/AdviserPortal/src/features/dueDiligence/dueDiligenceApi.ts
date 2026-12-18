import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** A person of the firm as a read names them: the name the record kept. */
export type PersonRef = { id: string; name: string };

export type Address = { lines: string[]; country: string; countryName: string };

export type Person = {
  firstName: string | null;
  middleNames: string | null;
  familyName: string | null;
  dateOfBirth: string | null;
  address: Address | null;
};

/** due-diligence-entities R13, R14: the particulars of an entity; the Customer party of a trust also has its classes
 * and objects. */
export type Entity = {
  legalName: string | null;
  legalForm: string | null;
  country: string | null;
  countryName: string | null;
  registrationNumber: string | null;
  formedOn: string | null;
  address: Address | null;
  structure: string | null;
  beneficiaryClasses?: string | null;
  charitableObjects?: string | null;
};

/** due-diligence-entities R16 to R20: what a related party is to the Customer. */
export type Standing = {
  positions: string[];
  beneficialOwner: string[] | null;
  actsOnBehalf: boolean;
  authority: string | null;
  holdsLogin: boolean;
  note: string | null;
};

/**
 * due-diligence-entities R41: a party of the staff read, a `Person` with `person` or an `Entity` with `entity`. A
 * related party also has what it is to the Customer and its own `missing`.
 */
export type Party = {
  id: string;
  kind: string;
  role: string;
  person?: Person;
  entity?: Entity;
  underDueDiligence?: boolean;
  unverified?: string[];
  missing?: string[];
  /** due-diligence-identity-checks R33. */
  linkOpen?: boolean;
  /** due-diligence-reliance R33: a verification by reliance in force covers a particular of the party. */
  reliedOn?: boolean;
  /** due-diligence-reliance R33: such a verification has its records requested and not received. */
  relianceRecordsAwaited?: boolean;
} & Partial<Standing>;

/** A person with no particulars: what a page draws for a party that is not a person. */
export const noPerson: Person = { firstName: null, middleNames: null, familyName: null, dateOfBirth: null, address: null };

export type Amount = { amount: number; currency: string };

export type Relationship = {
  purpose: string | null;
  sourceOfFunds: string | null;
  expectedDeposits: Amount | null;
  expectedActivity: string | null;
  /** due-diligence-enhanced R10: at either level. */
  sourceOfWealth: string | null;
};

/** due-diligence-enhanced R6: the enhanced part of a submission. */
export type Enhanced = { circumstances: string[]; reason: string; examines: string[]; riskMitigated?: string | null };

export type RiskRating = { name: string; band: string };

/** A decision; the rating, its reason and the note of an approval are left out for an Adviser (due-diligence-decision R40). */
export type Decision = {
  outcome: string;
  by: PersonRef;
  at: string;
  adviser: PersonRef;
  level: string | null;
  note?: string | null;
  riskRating?: RiskRating | null;
  riskRatingReason?: string | null;
  /** due-diligence-enhanced R29: the indicators kept at the decision; `null` for a decision from before KY5. */
  indicators?: string[] | null;
  /** due-diligence-screening R39: whether the record was screened at the decision; `null` for one from before KY6. */
  screened?: boolean | null;
};

/**
 * due-diligence-screening R41: the screening of the record. Every caller reads `state` and `approvalWaits`; the three
 * others are left out for a caller who does not hold `due-diligence.screen`.
 */
export type RecordScreening = {
  state: string;
  approvalWaits: boolean;
  screened?: boolean;
  hitsToDecide?: number;
  matches?: string[];
};

/**
 * due-diligence-review R34: the review of an approved record, `null` for any other. `reasons` are the kinds of the open
 * reasons the caller may read; `nextReviewOn` is left out for a caller who does not hold `due-diligence.approve`.
 */
export type RecordReview = {
  due: boolean;
  dueSince: string | null;
  lastReviewedAt: string | null;
  reasons: string[];
  nextReviewOn?: string | null;
};

export type Returned = { by: PersonRef; at: string; note: string };

export type Discarded = { by: PersonRef; at: string };

export type CurrentSubmission = {
  number: number;
  status: string;
  submittedBy: PersonRef | null;
  submittedAt: string | null;
  returned: Returned | null;
  decision: Decision | null;
};

/** due-diligence-records R20, due-diligence-decision R39: the staff read of a record. */
export type DueDiligenceRecord = {
  holderKind: string | null;
  /** due-diligence-enhanced R34: the level of the current submission, `Standard` for a Customer with no record. */
  level: string;
  enhanced: Enhanced | null;
  /** due-diligence-enhanced R13, R15: the indicators the caller reads. */
  indicators: string[];
  /** due-diligence-screening R41. */
  screening: RecordScreening;
  /** due-diligence-review R34. */
  review: RecordReview | null;
  parties: Party[];
  relationship: Relationship;
  missing: string[];
  status: string;
  change: string | null;
  since: string | null;
  ready: boolean;
  submission: CurrentSubmission | null;
  approved: { number: number; decision: Decision; evidenceWithdrawn: boolean } | null;
  updatedBy: PersonRef | null;
  updatedAt: string | null;
  rowVersion: string | null;
};

export type Certification = { certifierName: string; capacity: string; certifiedOn: string };

export type DocumentCopy = {
  id: string;
  contentType: string;
  sizeBytes: number;
  sha256: string;
  uploadedBy: PersonRef;
  uploadedAt: string;
};

export type IdentityDocument = {
  id: string;
  type: string;
  /** due-diligence-enhanced R20: `Identity` or `Supporting`. */
  group: string;
  description: string | null;
  issuingCountry: string | null;
  issuingCountryName: string | null;
  number: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  expired: boolean | null;
  certification: Certification | null;
  inEvidence: boolean;
  sameNumber: { customers: PersonRef[]; elsewhere: boolean };
  copies: DocumentCopy[];
  recordedBy: PersonRef;
  recordedAt: string;
};

/** due-diligence-reliance §8.1: the verification records of a verification by reliance. */
export type RelianceRecords = {
  state: string;
  requestedOn: string | null;
  requestedBy: PersonRef | null;
  receivedOn: string | null;
  receivedBy: PersonRef | null;
  note: string | null;
  documents: string[];
};

/** due-diligence-reliance R32: what a verification by reliance gains; `ended` is the day its arrangement ended. */
export type VerificationReliance = {
  arrangement: { id: string; firmName: string; basis: string; ended: string | null };
  records: RelianceRecords;
};

export type Verification = {
  id: string;
  method: string;
  verifies: string[];
  /** due-diligence-enhanced R36: what it kept, `null` for what it did not verify. */
  verified: {
    firstName: string | null;
    middleNames: string | null;
    familyName: string | null;
    dateOfBirth: string | null;
    address: Address | null;
    sourceOfWealth: string | null;
    sourceOfFunds: string | null;
    /** due-diligence-entities R43: what a verification of an entity or of an authority kept. */
    legalName?: string | null;
    registrationNumber?: string | null;
    legalForm?: string | null;
    country?: string | null;
    countryName?: string | null;
    formedOn?: string | null;
    structure?: string | null;
    authority?: string | null;
  };
  matchesParticulars: boolean;
  documents: string[];
  verifiedOn: string;
  source: string | null;
  sourceReference: string | null;
  note: string | null;
  verifiedBy: PersonRef;
  recordedAt: string;
  withdrawn: { by: PersonRef; at: string; reason: string } | null;
  /** due-diligence-identity-checks R32: the ids of the checks it rests on. */
  identityChecks?: string[];
  /** due-diligence-identity-checks R27, R28: what binds the person to the identity, `null` for none. */
  link?: VerificationLink | null;
  /** due-diligence-reliance R32: the arrangement and the verification records of a verification by reliance. */
  reliance?: VerificationReliance | null;
};

/** due-diligence-identity-checks §8.1: a receipt a completed link by first payment kept. */
export type LinkReceipt = { transaction: string; valueDate: string; payerName: string | null; payerAccount: string | null };

export type VerificationLink = {
  mechanism: string;
  note: string | null;
  open: boolean;
  completed: { on: string; by: PersonRef; at: string; note: string | null; receipt: LinkReceipt | null } | null;
};

/** due-diligence-identity-checks §8.1: one source's answer, each of the three `Matched`, `NotMatched` or `NotChecked`. */
export type IdentityCheckResult = { source: string; name: string; dateOfBirth: string; document: string; detail: string | null };

/** due-diligence-identity-checks R32, §8.1: a check of a person, on the party entry of the evidence read. */
export type IdentityCheck = {
  id: string;
  status: string;
  checked: { firstName: string | null; middleNames: string | null; familyName: string | null; dateOfBirth: string | null };
  submission: number;
  matchesParticulars: boolean;
  document: { id: string; type: string; issuingCountry: string | null; removed: boolean } | null;
  consent: { givenOn: string; how: string };
  connection: string;
  country: string;
  countryName: string;
  requestedBy: PersonRef;
  requestedAt: string;
  attempts: number;
  lastAttemptAt: string | null;
  lastFailure: string | null;
  answeredAt: string | null;
  reference: string | null;
  results: IdentityCheckResult[];
  cancelled: { by: PersonRef; at: string } | null;
  inEvidence: boolean;
};

/** due-diligence-identity-checks R32: the Tenant's identity check connection, `null` for none. */
export type IdentityCheckProvider = { connection: string; country: string; countryName: string };

export type EvidenceParty = {
  id: string;
  kind: string;
  role: string;
  /** due-diligence-entities R43: a party of the record that is not in the current submission. */
  former?: boolean;
  /** adviser-portal-due-diligence-entities S1: the name of a former party, left out when it has none. */
  name?: string | null;
  underDueDiligence?: boolean;
  unverified: string[];
  documents: IdentityDocument[];
  verifications: Verification[];
  /** due-diligence-identity-checks R32: every check of the party, oldest first. */
  identityChecks?: IdentityCheck[];
  /** due-diligence-identity-checks R30: a link of an electronic verification of the party is open. */
  linkOpen?: boolean;
};

/** due-diligence-evidence R31: the evidence read. */
export type Evidence = {
  parties: EvidenceParty[];
  upload: { enabled: boolean; maxFileBytes: number; contentTypes: string[] };
  /** due-diligence-identity-checks R32. */
  identityCheckProvider?: IdentityCheckProvider | null;
};

export type Submission = {
  number: number;
  status: string;
  submittedBy: PersonRef | null;
  submittedAt: string | null;
  returned: Returned | null;
  decision: Decision | null;
  discarded: Discarded | null;
  /** due-diligence-enhanced R35. */
  level: string | null;
};

/** due-diligence-decision R41: one submission, as it was. */
export type SubmissionItem = Submission & {
  /** due-diligence-entities R42: the parties that were in it. */
  parties: ({ id: string; kind: string; role: string; person?: Person; entity?: Entity } & Partial<Standing>)[];
  relationship: Relationship;
  /** due-diligence-enhanced R35: a discarded submission has none. */
  enhanced?: Enhanced | null;
  restsOn: string[];
  /** due-diligence-review R37: the ids of the review reasons it answers that the caller reads. */
  answers: string[];
};

export type Restriction = {
  id: string;
  reason: string;
  setBy: PersonRef;
  setAt: string;
  lifted: { by: PersonRef; at: string; note: string } | null;
};

export type DocumentRead = { kind: string; fileId: string | null; readBy: PersonRef; readAt: string };

/** C of adviser-portal-due-diligence "Calls". */
export function customerPath(customerId: string) {
  return `/users/customers/${customerId}`;
}

export function dueDiligencePath(customerId: string) {
  return `${customerPath(customerId)}/due-diligence`;
}

/** The tags every write of a record changes: the record, its evidence and submissions, and the Customer's item and
 * list, which carry the state of the record (and the count of what waits). */
function recordTags(customerId: string) {
  return [
    { type: "DueDiligence" as const, id: customerId },
    { type: "DueDiligenceEvidence" as const, id: customerId },
    { type: "DueDiligenceSubmission" as const, id: customerId },
    { type: "Customer" as const, id: customerId },
    "Customer" as const,
  ];
}

/** A restriction changes the restrictions and the Customer's item and list, which carry `restricted`. */
function restrictionTags(customerId: string) {
  return [{ type: "Restriction" as const, id: customerId }, { type: "Customer" as const, id: customerId }, "Customer" as const];
}

export type AddressBody = { lines: string[]; country: string | null };

export type PersonBody = {
  firstName: string | null;
  middleNames: string | null;
  familyName: string | null;
  dateOfBirth: string | null;
  address: AddressBody | null;
};

export type EntityBody = {
  legalName: string | null;
  legalForm: string | null;
  country: string | null;
  registrationNumber: string | null;
  formedOn: string | null;
  address: AddressBody | null;
  structure: string | null;
  beneficiaryClasses?: string | null;
  charitableObjects?: string | null;
};

/** An entry of `parties` of the write (due-diligence-entities R40): a related entry also carries its standing. */
export type PartyBody = { id?: string; role: string; person?: PersonBody; entity?: EntityBody } & Partial<Standing>;

/** The body of the record form, due-diligence-records R22, due-diligence-entities R40. */
export type SaveRecordBody = {
  holderKind: string;
  parties: PartyBody[];
  relationship: Relationship;
  /** due-diligence-enhanced R6: in every body, `null` at the standard level. */
  enhanced: Enhanced | null;
  rowVersion: string | null;
};

/** The body of the form of a document, due-diligence-evidence R7 to R9. */
export type RecordDocumentBody = {
  type: string;
  description: string | null;
  issuingCountry: string | null;
  number: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  certification: Certification | null;
};

/** The body of the form of a verification, due-diligence-evidence R23: no name and no date of birth. */
export type RecordVerificationBody = {
  verifies: string[];
  method: string;
  documents: string[];
  verifiedOn: string;
  source: string | null;
  sourceReference: string | null;
  note: string | null;
  rowVersion: string | null;
  /** due-diligence-identity-checks R23: the checks it rests on, left out when none is ticked. */
  identityChecks?: string[];
  /** due-diligence-identity-checks R27: for an electronic check only, `null` when none is stated. */
  link?: { mechanism: string; note: string | null; completedOn: string | null } | null;
  /** due-diligence-reliance R13: the inward arrangement in force of a verification by reliance; for that method only. */
  relianceArrangement?: string | null;
};

/** due-diligence-identity-checks §8.1: asking for a check of a person. */
export type AskIdentityCheckBody = { document: string | null; consent: { givenOn: string; how: string }; rowVersion: string | null };

/** due-diligence-identity-checks §8.1: completing a link. */
export type CompleteLinkBody = { completedOn: string; note: string | null; receipt: string | null };

/** The actions of a record: `submissions` starts a change. */
export type RecordAction = "submit" | "return" | "discard" | "submissions" | "approve" | "decline";

export const dueDiligenceApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getDueDiligence: builder.query<DueDiligenceRecord, string>({
      query: (customerId) => dueDiligencePath(customerId),
      providesTags: (_result, _error, customerId) => [{ type: "DueDiligence", id: customerId }],
    }),
    getEvidence: builder.query<Evidence, string>({
      query: (customerId) => `${dueDiligencePath(customerId)}/evidence`,
      providesTags: (_result, _error, customerId) => [{ type: "DueDiligenceEvidence", id: customerId }],
    }),
    getSubmissions: builder.query<PagedList<Submission>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${dueDiligencePath(customerId)}/submissions?page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => [{ type: "DueDiligenceSubmission", id: args.customerId }],
    }),
    getSubmission: builder.query<SubmissionItem, { customerId: string; number: number }>({
      query: ({ customerId, number }) => `${dueDiligencePath(customerId)}/submissions/${number}`,
      providesTags: (_result, _error, args) => [{ type: "DueDiligenceSubmission", id: args.customerId }],
    }),
    getRestrictions: builder.query<PagedList<Restriction>, { customerId: string; page: number }>({
      query: ({ customerId, page }) => `${customerPath(customerId)}/restrictions?page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => [{ type: "Restriction", id: args.customerId }],
    }),
    getDocumentReads: builder.query<PagedList<DocumentRead>, { customerId: string; documentId: string; page: number }>({
      query: ({ customerId, documentId, page }) =>
        `${dueDiligencePath(customerId)}/documents/${documentId}/reads?page=${page}&pageSize=20`,
      providesTags: (_result, _error, args) => [{ type: "DueDiligenceEvidence", id: args.customerId }],
    }),
    saveDueDiligence: builder.mutation<void, { customerId: string; body: SaveRecordBody }>({
      query: ({ customerId, body }) => ({ url: dueDiligencePath(customerId), method: "PUT", body }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    recordAction: builder.mutation<unknown, { customerId: string; action: RecordAction; body: Record<string, unknown> }>({
      query: ({ customerId, action, body }) => ({ url: `${dueDiligencePath(customerId)}/${action}`, method: "POST", body }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    recordDocument: builder.mutation<{ id: string }, { customerId: string; partyId: string; body: RecordDocumentBody }>({
      query: ({ customerId, partyId, body }) => ({
        url: `${dueDiligencePath(customerId)}/parties/${partyId}/documents`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    removeDocument: builder.mutation<void, { customerId: string; documentId: string }>({
      query: ({ customerId, documentId }) => ({
        url: `${dueDiligencePath(customerId)}/documents/${documentId}`,
        method: "DELETE",
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    removeCopy: builder.mutation<void, { customerId: string; documentId: string; fileId: string }>({
      query: ({ customerId, documentId, fileId }) => ({
        url: `${dueDiligencePath(customerId)}/documents/${documentId}/files/${fileId}`,
        method: "DELETE",
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    recordVerification: builder.mutation<{ id: string }, { customerId: string; partyId: string; body: RecordVerificationBody }>({
      query: ({ customerId, partyId, body }) => ({
        url: `${dueDiligencePath(customerId)}/parties/${partyId}/verifications`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    withdrawVerification: builder.mutation<void, { customerId: string; verificationId: string; reason: string }>({
      query: ({ customerId, verificationId, reason }) => ({
        url: `${dueDiligencePath(customerId)}/verifications/${verificationId}/withdraw`,
        method: "POST",
        body: { reason },
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    // due-diligence-reliance R18, R19: the request and the receipt of the verification records of a verification by reliance.
    requestRelianceRecords: builder.mutation<void, { customerId: string; verificationId: string; requestedOn: string }>({
      query: ({ customerId, verificationId, requestedOn }) => ({
        url: `${dueDiligencePath(customerId)}/verifications/${verificationId}/records/request`,
        method: "POST",
        body: { requestedOn },
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    receiveRelianceRecords: builder.mutation<
      void,
      { customerId: string; verificationId: string; body: { receivedOn: string; documents: string[]; note: string | null } }
    >({
      query: ({ customerId, verificationId, body }) => ({
        url: `${dueDiligencePath(customerId)}/verifications/${verificationId}/records/receive`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    askIdentityCheck: builder.mutation<{ id: string }, { customerId: string; partyId: string; body: AskIdentityCheckBody }>({
      query: ({ customerId, partyId, body }) => ({
        url: `${dueDiligencePath(customerId)}/parties/${partyId}/identity-checks`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    cancelIdentityCheck: builder.mutation<void, { customerId: string; checkId: string }>({
      query: ({ customerId, checkId }) => ({
        url: `${dueDiligencePath(customerId)}/identity-checks/${checkId}/cancel`,
        method: "POST",
        body: {},
      }),
      // A refusal means that it was answered in between: the evidence is read again either way.
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    completeLink: builder.mutation<void, { customerId: string; verificationId: string; body: CompleteLinkBody }>({
      query: ({ customerId, verificationId, body }) => ({
        url: `${dueDiligencePath(customerId)}/verifications/${verificationId}/link/complete`,
        method: "POST",
        body,
      }),
      invalidatesTags: (_result, _error, args) => recordTags(args.customerId),
    }),
    restrictCustomer: builder.mutation<{ id: string }, { customerId: string; reason: string }>({
      query: ({ customerId, reason }) => ({ url: `${customerPath(customerId)}/restrictions`, method: "POST", body: { reason } }),
      invalidatesTags: (_result, _error, args) => restrictionTags(args.customerId),
    }),
    liftRestriction: builder.mutation<void, { customerId: string; restrictionId: string; note: string }>({
      query: ({ customerId, restrictionId, note }) => ({
        url: `${customerPath(customerId)}/restrictions/${restrictionId}/lift`,
        method: "POST",
        body: { note },
      }),
      invalidatesTags: (_result, _error, args) => restrictionTags(args.customerId),
    }),
  }),
});

export const {
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useGetSubmissionsQuery,
  useGetSubmissionQuery,
  useGetRestrictionsQuery,
  useGetDocumentReadsQuery,
  useSaveDueDiligenceMutation,
  useRecordActionMutation,
  useRecordDocumentMutation,
  useRemoveDocumentMutation,
  useRemoveCopyMutation,
  useRecordVerificationMutation,
  useWithdrawVerificationMutation,
  useRequestRelianceRecordsMutation,
  useReceiveRelianceRecordsMutation,
  useAskIdentityCheckMutation,
  useCancelIdentityCheckMutation,
  useCompleteLinkMutation,
  useRestrictCustomerMutation,
  useLiftRestrictionMutation,
} = dueDiligenceApi;

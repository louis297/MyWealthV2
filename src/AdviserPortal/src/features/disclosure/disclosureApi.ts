import type { PersonRef } from "@/features/dueDiligence/dueDiligenceApi";
import { api } from "@/shared/api/api";

/** advice-disclosure R6, R9: a section of a version. `text` and `changedIn` are `null` when the firm states nothing there. */
export type StatementSection = { section: string; stage: string; text: string | null; changedIn: number | null };

/** advice-disclosure R12: the advisory fee schedule of one currency that applies on a day. */
export type FeeRates = { currency: string; effectiveFrom: string; bands: { from: number; ratePercent: number }[] };

/** advice-disclosure R35: a line of the list of versions, the latest first. */
export type StatementVersionLine = { version: number; writtenAt: string; materialChanges: string[]; changeNote: string | null };

/** advice-disclosure R35: one version by its number, with no fee schedule: the rates are of a day. */
export type StatementVersion = { version: number; writtenAt: string | null; changeNote: string | null; sections: StatementSection[] };

/** advice-disclosure R35: the current version, or version 0 while none was written. */
export type DisclosureStatement = StatementVersion & { advisoryFeeSchedules: FeeRates[]; versions: StatementVersionLine[] };

/** What a firm states about an Adviser (advice-disclosure R13). `null` in version 0. */
export type AdviserStatementValues = { financialAdviser: boolean | null; reliability: string | null };

/** advice-disclosure R15: a line of the list of versions, the latest first. */
export type AdviserStatementVersionLine = { version: number; writtenAt: string; material: boolean };

/** advice-disclosure R15: one version of an adviser statement by its number. */
export type AdviserStatementVersion = AdviserStatementValues & {
  adviser: PersonRef;
  version: number;
  changedIn: number | null;
  writtenBy: PersonRef | null;
  writtenAt: string | null;
};

/** advice-disclosure R15: the current version, or version 0 while none was written. */
export type AdviserStatement = AdviserStatementVersion & { versions: AdviserStatementVersionLine[] };

/** advice-disclosure R15: an Adviser's own read, which does not say who wrote it. */
export type MyAdviserStatement = Omit<AdviserStatement, "writtenBy">;

/** advice-disclosure R13, R14: the whole statement of a new version, with the number of the one it replaces. */
export type AdviserStatementBody = { replaces: number; financialAdviser: boolean; reliability: string | null; material: boolean };

/** advice-disclosure R36: a section with a text in the current version, and what the lines in force hold of it. */
export type SectionDisclosure = {
  section: string;
  stage: string;
  state: string;
  changedIn: number;
  given: { lineId: string; statementVersion: number; givenOn: string } | null;
  changes: { version: number; writtenAt: string; changeNote: string | null }[];
  /** On `Fees` only (R28): the first day of a fee schedule that took effect after the section was given. */
  feeScheduleChangedOn?: string | null;
};

/** advice-disclosure R26: the statement about the Adviser the Customer is assigned to now. */
export type AdviserDisclosure = AdviserStatementValues & {
  person: PersonRef;
  version: number;
  state: string;
  changedIn: number | null;
  given: { lineId: string; adviserVersion: number; givenOn: string } | null;
};

/** advice-disclosure R36: a line in the list of a Customer, withdrawn ones too. */
export type DisclosureLineRow = {
  id: string;
  givenOn: string;
  channel: string;
  inWriting: boolean;
  writtenOffered: boolean | null;
  statementVersion: number | null;
  sections: string[];
  adviser: (PersonRef & { version: number }) | null;
  acknowledgedOn: string | null;
  withdrawn: boolean;
  recordedBy: PersonRef;
  recordedAt: string;
};

/** advice-disclosure R36: what a Customer was given of the disclosure, and the lines that say so. */
export type CustomerDisclosures = {
  statementVersion: number;
  natureAndScope: string;
  advice: string;
  sections: SectionDisclosure[];
  adviser: AdviserDisclosure;
  lines: DisclosureLineRow[];
};

/** advice-disclosure R37: one line with the texts as the versions it names have them. */
export type DisclosureLine = {
  id: string;
  givenOn: string;
  channel: string;
  inWriting: boolean;
  writtenOffered: boolean | null;
  firm: string;
  statement: { version: number; sections: { section: string; stage: string; text: string }[] } | null;
  /** The rates of the day of the line, only when it names `Fees`. */
  advisoryFeeSchedules?: FeeRates[];
  adviser: (PersonRef & AdviserStatementValues & { version: number }) | null;
  note: string | null;
  recordedBy: PersonRef;
  recordedAt: string;
  acknowledgement: { on: string; channel: string; note: string | null; recordedBy: PersonRef; recordedAt: string } | null;
  withdrawn: { by: PersonRef; at: string; note: string } | null;
};

/** advice-disclosure R18: what a person states that a Customer was given. */
export type DisclosureLineBody = {
  givenOn: string;
  channel: string;
  inWriting: boolean;
  writtenOffered: boolean | null;
  statementVersion: number | null;
  sections: string[];
  adviserId: string | null;
  adviserVersion: number | null;
  note: string | null;
};

/** advice-disclosure R21. */
export type AcknowledgementBody = { acknowledgedOn: string | null; channel: string | null; note: string | null };

type LineArgs = { customerId: string; disclosureId: string };

const ofAdviser = (_result: unknown, _error: unknown, { adviserId }: { adviserId: string }) => [
  { type: "AdviserStatement" as const, id: adviserId },
];

const ofCustomer = (_result: unknown, _error: unknown, { customerId }: { customerId: string }) => [
  { type: "CustomerDisclosures" as const, id: customerId },
];

/** A write of a line reads the disclosure of the Customer again, and a refusal too: a colleague may have been first (DS24). */
const afterWrite = (result: unknown, error: { status?: unknown } | undefined, args: LineArgs) =>
  error && error.status !== 400 ? [] : ofCustomer(result, error, args);

export const disclosureApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getDisclosureStatement: builder.query<DisclosureStatement, { tenantId: string }>({
      query: ({ tenantId }) => `/tenants/${tenantId}/disclosure-statement`,
    }),
    getDisclosureStatementVersion: builder.query<StatementVersion, { tenantId: string; number: string | number }>({
      query: ({ tenantId, number }) => `/tenants/${tenantId}/disclosure-statement/versions/${number}`,
    }),
    getAdviserStatement: builder.query<AdviserStatement, { adviserId: string }>({
      query: ({ adviserId }) => `/users/advisers/${adviserId}/adviser-statement`,
      providesTags: ofAdviser,
    }),
    getAdviserStatementVersion: builder.query<AdviserStatementVersion, { adviserId: string; number: string | number }>({
      query: ({ adviserId, number }) => `/users/advisers/${adviserId}/adviser-statement/versions/${number}`,
    }),
    /** For an Adviser only: another role gets a 404. */
    getMyAdviserStatement: builder.query<MyAdviserStatement, void>({
      query: () => "/users/me/adviser-statement",
    }),
    getCustomerDisclosures: builder.query<CustomerDisclosures, { customerId: string }>({
      query: ({ customerId }) => `/users/customers/${customerId}/disclosures`,
      providesTags: ofCustomer,
    }),
    getDisclosureLine: builder.query<DisclosureLine, LineArgs>({
      query: ({ customerId, disclosureId }) => `/users/customers/${customerId}/disclosures/${disclosureId}`,
      providesTags: ofCustomer,
    }),
    acknowledgeDisclosureLine: builder.mutation<void, LineArgs & { body: AcknowledgementBody }>({
      query: ({ customerId, disclosureId, body }) => ({
        url: `/users/customers/${customerId}/disclosures/${disclosureId}/acknowledgement`,
        method: "POST",
        body,
      }),
      invalidatesTags: afterWrite,
    }),
    withdrawDisclosureLine: builder.mutation<void, LineArgs & { body: { note: string } }>({
      query: ({ customerId, disclosureId, body }) => ({
        url: `/users/customers/${customerId}/disclosures/${disclosureId}/withdraw`,
        method: "POST",
        body,
      }),
      invalidatesTags: afterWrite,
    }),
    recordDisclosureLine: builder.mutation<{ id: string }, { customerId: string; body: DisclosureLineBody }>({
      query: ({ customerId, body }) => ({ url: `/users/customers/${customerId}/disclosures`, method: "POST", body }),
      invalidatesTags: (result, error, args) => (error ? [] : ofCustomer(result, error, args)),
    }),
    writeAdviserStatement: builder.mutation<void, { adviserId: string; body: AdviserStatementBody }>({
      query: ({ adviserId, body }) => ({ url: `/users/advisers/${adviserId}/adviser-statement`, method: "PUT", body }),
      // After a refusal the form keeps what it was read from (DS9).
      invalidatesTags: (result, error, args) => (error ? [] : ofAdviser(result, error, args)),
    }),
  }),
});

export const {
  useGetDisclosureStatementQuery,
  useGetDisclosureStatementVersionQuery,
  useGetAdviserStatementQuery,
  useGetAdviserStatementVersionQuery,
  useGetMyAdviserStatementQuery,
  useGetCustomerDisclosuresQuery,
  useGetDisclosureLineQuery,
  useRecordDisclosureLineMutation,
  useAcknowledgeDisclosureLineMutation,
  useWithdrawDisclosureLineMutation,
  useWriteAdviserStatementMutation,
} = disclosureApi;

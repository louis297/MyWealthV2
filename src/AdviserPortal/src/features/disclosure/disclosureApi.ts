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

const ofAdviser = (_result: unknown, _error: unknown, { adviserId }: { adviserId: string }) => [
  { type: "AdviserStatement" as const, id: adviserId },
];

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
  useWriteAdviserStatementMutation,
} = disclosureApi;

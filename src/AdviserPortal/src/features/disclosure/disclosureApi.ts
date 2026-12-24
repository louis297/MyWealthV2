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

export const disclosureApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getDisclosureStatement: builder.query<DisclosureStatement, { tenantId: string }>({
      query: ({ tenantId }) => `/tenants/${tenantId}/disclosure-statement`,
    }),
    getDisclosureStatementVersion: builder.query<StatementVersion, { tenantId: string; number: string | number }>({
      query: ({ tenantId, number }) => `/tenants/${tenantId}/disclosure-statement/versions/${number}`,
    }),
  }),
});

export const { useGetDisclosureStatementQuery, useGetDisclosureStatementVersionQuery } = disclosureApi;

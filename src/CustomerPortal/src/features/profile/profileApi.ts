import { api } from "@/shared/api/api";

/** interest-run R8: the Customer's own tax profile; `updatedBy` is null for a Customer. */
export type MyTaxProfile = {
  taxResidency: string;
  irdNumberHeld: boolean;
  rwtRatePercent: number | null;
  withholding: { kind: string; ratePercent: number; basis: string };
  updatedAt: string | null;
  rowVersion: string | null;
};

/** due-diligence-records R24, due-diligence-evidence R35, due-diligence-decision R43: the Customer's own read. */
export type MyDueDiligence = {
  status: "Approved" | "InProgress" | string;
  holderKind: string | null;
  parties: {
    kind: string;
    role: string;
    person: {
      firstName: string | null;
      middleNames: string | null;
      familyName: string | null;
      dateOfBirth: string | null;
      address: { lines: string[]; country: string; countryName: string } | null;
    };
    unverified: string[];
    documents: { type: string; recordedAt: string }[];
  }[];
  missing: string[];
  updatedAt: string | null;
};

export const profileApi = api.injectEndpoints({
  endpoints: (builder) => ({
    updateMe: builder.mutation<void, { name: string; rowVersion: string }>({
      query: (body) => ({
        url: "/users/me",
        method: "PUT",
        body,
      }),
      invalidatesTags: ["Me"],
    }),
    getMyDueDiligence: builder.query<MyDueDiligence, void>({
      query: () => "/users/me/due-diligence",
    }),
    getMyTaxProfile: builder.query<MyTaxProfile, void>({
      query: () => "/users/me/tax-profile",
    }),
    updateMePassword: builder.mutation<void, { currentPassword: string; newPassword: string }>({
      query: (body) => ({
        url: "/users/me/password",
        method: "PUT",
        body,
      }),
    }),
  }),
});

export const { useGetMyDueDiligenceQuery, useGetMyTaxProfileQuery, useUpdateMeMutation, useUpdateMePasswordMutation } = profileApi;

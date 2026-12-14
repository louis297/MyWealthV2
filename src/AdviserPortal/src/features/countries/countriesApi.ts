import { api } from "@/shared/api/api";

/** instrument-tax-attributes R6: an ISO 3166-1 alpha-2 code with its English short name. */
export type Country = { code: string; name: string };

export const countriesApi = api.injectEndpoints({
  endpoints: (builder) => ({
    // The list is a constant, sorted by name.
    getCountries: builder.query<Country[], void>({
      query: () => "/countries",
    }),
  }),
});

export const { useGetCountriesQuery } = countriesApi;

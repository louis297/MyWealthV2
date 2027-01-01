import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-units R41: the unit of a fund. `heldDate` is the day whose price is held, `dealtThrough` the last day whose
 * instructions are dealt, `waitingInstructions` how many wait for a price (fund-dealing R45), and `openPricingErrors` how many
 * pricing errors still wait for something (fund-pricing-errors R44). */
export type ManagedFundUnit = {
  instrumentId: string;
  symbol: string;
  launchPrice: number;
  pricedThrough: string | null;
  heldDate: string | null;
  lastPrice: { date: string; price: number } | null;
  unitsOnIssue: number;
  dealtThrough: string | null;
  waitingInstructions: number;
  openPricingErrors: number;
};

export type ManagedFundAccount = { id: string; currency: string; name: string; status: string };

/** fund-update R7, fund-limits R5: the part of a target investment mix in one asset category, with its range or two nulls. */
export type TargetMixRow = { category: string; percent: number; min: number | null; max: number | null };

/** managed-funds R8, §8.1: a fund as a list item has it. */
export type ManagedFund = {
  id: string;
  tenantId: string;
  name: string;
  baseCurrency: string;
  startDate: string;
  supervisorName: string | null;
  custodianName: string | null;
  status: string;
  isActive: boolean;
  valuedThrough: string | null;
  /** Null for a fund with no unit. */
  unit: ManagedFundUnit | null;
  /** fund-charges R40: the rate of today (UTC), or null. */
  managementFee: { ratePercent: number; effectiveFrom: string } | null;
  openFundChargePayments: number;
  /** fund-income R28: the first day of the tax settings, null for a fund with none, and the last day whose income is worked out. */
  multiRatePieFrom: string | null;
  /** fund-limits R34: the last day on which the fund is one, once the firm states it. */
  multiRatePieTo: string | null;
  incomeThrough: string | null;
  /** fund-tax R42: the last day whose income is attributed to the unit holders, and how many quarters are open (R30). */
  attributedThrough: string | null;
  openFundTaxQuarters: number;
  /** fund-update R46: the rows of the target investment mix of today, null for a fund with none. */
  targetInvestmentMix: TargetMixRow[] | null;
  /** fund-update R42: the latest quarter end whose fund update is released. */
  latestFundUpdate: string | null;
  /** fund-limits R34: the last day whose limits are checked, null before the first and for a fund with no unit, and how many limit
   * breaches are open and how many nobody assessed, without those that were withdrawn. */
  limitsCheckedThrough: string | null;
  openLimitBreaches: number;
  unassessedLimitBreaches: number;
  accounts: ManagedFundAccount[];
  rowVersion: string;
};

/** managed-funds R17: active and inactive. */
export type ManagedFundBankAccount = {
  id: string;
  currency: string;
  bankName: string;
  accountName: string;
  accountNumber: string;
  isActive: boolean;
};

/** managed-funds R18: active and inactive. */
export type ManagedFundSafekeepingAccount = {
  id: string;
  currency: string;
  custodianName: string;
  accountName: string;
  accountNumber: string;
  isActive: boolean;
};

/** The fund read by itself. */
export type ManagedFundDetail = ManagedFund & {
  /** fund-limits R34: the state of the latest quarter end of a fund that is stated as a multi-rate PIE, null for one with none. */
  pieRequirements: { quarterEnd: string; state: string } | null;
  bankAccounts: ManagedFundBankAccount[];
  safekeepingAccounts: ManagedFundSafekeepingAccount[];
};

/** managed-funds R9: the body of a new fund. */
export type NewManagedFund = {
  name: string;
  baseCurrency: string;
  startDate: string;
  supervisorName: string | null;
  custodianName: string | null;
};

/** managed-funds R10: the details of a fund, sent whole. */
export type ManagedFundDetails = Omit<NewManagedFund, "baseCurrency"> & { rowVersion: string };

/** fund-valuation R25: a day as a list item has it. */
export type FundValuationSummary = {
  date: string;
  baseCurrency: string;
  assets: number;
  liabilities: number;
  netAssetValue: number;
  complete: boolean;
  incompleteLines: number;
};

/** fund-valuation R26: a line with the fields of its kind; the server leaves out the fields of another kind. */
export type FundValuationLine = {
  kind: string;
  side: string;
  /** Null on a charge of the fund, which is on no account (fund-charges R40). */
  accountId: string | null;
  accountName: string | null;
  corporateActionId?: string;
  symbol?: string;
  name?: string;
  exDay?: string;
  /** fund-pricing-errors R44: the pricing error of a CompensationReceivable line. */
  pricingErrorId?: string;
  /** fund-dealing R45, fund-pricing-errors R44: the dealing settlement of an ApplicationsReceivable, a RedemptionsPayable or a
   * CompensationPayable line. */
  dealingSettlementId?: string;
  pricingDay?: string;
  direction?: string;
  currency: string;
  grossAmount?: number;
  foreignTax?: number;
  amount: number;
  cash?: number;
  holdingsValue?: number;
  valuationComplete?: boolean;
  unvaluedCount?: number;
  status: string;
  fx: { rate: number; date: string; source: string } | null;
  value: number | null;
  /** fund-charges R18, R40: what a charge had accrued by the end of the day, and what of it was paid. */
  accrued?: number;
  paid?: number;
  fundExpenseId?: string;
  fundExpenseName?: string;
  /** fund-tax R42: the quarter of a TaxPayable or a TaxReceivable line. */
  fundTaxQuarterId?: string;
  taxYear?: number;
  quarter?: number;
};

/** fund-valuation R26: one day with its lines. */
export type FundValuation = FundValuationSummary & { managedFundId: string; lines: FundValuationLine[]; valuedAt: string };

/** fund-pricing-errors R44: the pricing error that names the day of a unit price. */
export type UnitPricePricingError = { id: string; status: string; correctPrice: number; errorPercent: number };

/** fund-units R42: a row of the list of unit prices. */
export type UnitPriceSummary = {
  date: string;
  status: string;
  basis: string;
  currency: string;
  price: number | null;
  workedOutPrice: number | null;
  netAssetValue: number;
  unitsOnIssue: number;
  movePercent: number | null;
  holdReasons: string[];
  pricingError: UnitPricePricingError | null;
};

type PersonRef = { id: string; name: string };

/** fund-units R43: the unit price record of a day. `allowed` names the ways out it takes now. */
export type UnitPrice = UnitPriceSummary & {
  managedFundId: string;
  priceDecimals: number;
  valuationComplete: boolean;
  previous: { date: string; price: number } | null;
  priceMoveLimitPercent: number;
  allowed: string[];
  statedValue: {
    netAssetValue: number;
    price: number;
    movePercent: number | null;
    reason: string;
    statedBy: PersonRef;
    statedAt: string;
  } | null;
  publishedAt: string | null;
  decision: { kind: string; reason: string; decidedBy: PersonRef; decidedAt: string } | null;
  workedOutAt: string;
  rowVersion: string;
};

/** fund-units R27 to R31: the ways out of a held price, and what each sends. */
export type UnitPriceDecision =
  | { action: "release" | "pass"; body: { reason: string; rowVersion: string } }
  | { action: "stated-value"; body: { netAssetValue: number; reason: string; rowVersion: string } }
  | { action: "stated-value/approve" | "stated-value/withdraw"; body: { rowVersion: string } };

/** fund-units R44: an account that holds units, with the name and the address of its Customer now. */
export type UnitHolder = {
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  address: { lines: string[]; country: string; countryName: string } | null;
  units: number;
  firstIssuedOn: string;
  lastChangedOn: string;
};

/** fund-units R44: the register now, or at the end of a day. */
export type UnitRegister = PagedList<UnitHolder> & { managedFundId: string; date: string | null; unitsOnIssue: number };

/** fund-units R45, fund-dealing R45: a line of the register. */
export type UnitRegisterLine = {
  id: string;
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  date: string;
  kind: string;
  units: number;
  recordedAt: string;
  reason: string;
  dealingInstructionId: string | null;
  transactionId: string;
  /** fund-pricing-errors R44: the pricing error of a line of a compensation. */
  pricingErrorId?: string | null;
};

/** fund-units R9, fund-dealing R4, fund-pricing-errors R4: the nine fields of a row of pricing settings. A field that a body leaves
 * out takes its starting value, so a form sends every one. */
export type PricingTerms = {
  pricingWeekdays: string[];
  priceDecimals: number;
  unitDecimals: number;
  priceMoveLimitPercent: number;
  /** UTC, `HH:mm`. */
  cutOffTime: string;
  minimumApplicationAmount: number;
  minimumHoldingUnits: number;
  pricingErrorThresholdPercent: number;
  minimumCompensationAmount: number;
};

/** fund-units R46: a row of pricing settings. `effectiveFrom` is null on the first row. */
export type PricingSettings = PricingTerms & {
  id: string;
  effectiveFrom: string | null;
  state: "InEffect" | "Pending";
  rowVersion: string;
};

const base = (fundId: string) => `/managed-funds/${fundId}`;

/** A query string of the arguments that are given. */
export function query(args: Record<string, string | number | boolean | undefined>) {
  const params = new URLSearchParams();
  for (const [name, value] of Object.entries(args)) {
    if (value !== undefined && value !== "" && value !== false) {
      params.set(name, String(value));
    }
  }
  const text = params.toString();
  return text ? `?${text}` : "";
}

type OfFund<T = object> = { fundId: string } & T;

export const managedFundsApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getManagedFunds: builder.query<PagedList<ManagedFund>, { enabledOnly?: boolean; page?: number; pageSize: number }>({
      query: ({ enabledOnly, page, pageSize }) => `/managed-funds${query({ enabledOnly, page, pageSize })}`,
      providesTags: ["ManagedFund"],
    }),
    getManagedFund: builder.query<ManagedFundDetail, string>({
      query: (id) => base(id),
      providesTags: (_result, _error, id) => [{ type: "ManagedFund", id }],
    }),
    openManagedFund: builder.mutation<{ id: string }, NewManagedFund>({
      query: (body) => ({ url: "/managed-funds", method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changeManagedFund: builder.mutation<void, { id: string; body: ManagedFundDetails }>({
      query: ({ id, body }) => ({ url: base(id), method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    closeManagedFund: builder.mutation<void, { id: string; rowVersion: string }>({
      query: ({ id, rowVersion }) => ({ url: `${base(id)}/close`, method: "POST", body: { rowVersion } }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    reopenManagedFund: builder.mutation<void, { id: string; rowVersion: string }>({
      query: ({ id, rowVersion }) => ({ url: `${base(id)}/reopen`, method: "POST", body: { rowVersion } }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    openFundAccount: builder.mutation<{ id: string }, OfFund<{ currency: string; name?: string }>>({
      query: ({ fundId, ...body }) => ({ url: `${base(fundId)}/accounts`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund", "Account"]),
    }),
    getFundValuations: builder.query<
      PagedList<FundValuationSummary>,
      OfFund<{ from?: string; to?: string; complete?: string; page?: number; pageSize: number }>
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/valuations${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundValuation: builder.query<FundValuation, OfFund<{ date: string }>>({
      query: ({ fundId, date }) => `${base(fundId)}/valuations/${date}`,
      providesTags: ["ManagedFund"],
    }),
    setUpFundUnit: builder.mutation<{ id: string }, OfFund<{ body: PricingTerms & { symbol: string; launchPrice: number; rowVersion: string } }>>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/unit`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    getUnitPrices: builder.query<
      PagedList<UnitPriceSummary>,
      OfFund<{ status?: string; from?: string; to?: string; page?: number; pageSize: number }>
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/unit-prices${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getUnitPrice: builder.query<UnitPrice, OfFund<{ date: string }>>({
      query: ({ fundId, date }) => `${base(fundId)}/unit-prices/${date}`,
      providesTags: ["ManagedFund"],
    }),
    decideUnitPrice: builder.mutation<void, OfFund<{ date: string; decision: UnitPriceDecision }>>({
      query: ({ fundId, date, decision }) => ({
        url: `${base(fundId)}/unit-prices/${date}/${decision.action}`,
        method: "POST",
        body: decision.body,
      }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    getUnitRegister: builder.query<UnitRegister, OfFund<{ date?: string; page?: number; pageSize: number }>>({
      query: ({ fundId, ...args }) => `${base(fundId)}/unit-register${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getUnitRegisterLines: builder.query<
      PagedList<UnitRegisterLine>,
      OfFund<{ accountId?: string; from?: string; to?: string; page?: number; pageSize: number }>
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/unit-register/lines${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getPricingSettings: builder.query<PagedList<PricingSettings>, string>({
      query: (fundId) => `${base(fundId)}/unit-pricing-settings?pageSize=100`,
      providesTags: ["ManagedFund"],
    }),
    getPricingSettingsRow: builder.query<PricingSettings, OfFund<{ settingsId: string }>>({
      query: ({ fundId, settingsId }) => `${base(fundId)}/unit-pricing-settings/${settingsId}`,
      providesTags: ["ManagedFund"],
    }),
    addPricingSettings: builder.mutation<{ id: string }, OfFund<{ body: PricingTerms & { effectiveFrom: string } }>>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/unit-pricing-settings`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changePricingSettings: builder.mutation<
      void,
      OfFund<{ settingsId: string; body: PricingTerms & { effectiveFrom: string; rowVersion: string } }>
    >({
      query: ({ fundId, settingsId, body }) => ({ url: `${base(fundId)}/unit-pricing-settings/${settingsId}`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    removePricingSettings: builder.mutation<void, OfFund<{ settingsId: string }>>({
      query: ({ fundId, settingsId }) => ({ url: `${base(fundId)}/unit-pricing-settings/${settingsId}`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
  }),
});

export const {
  useGetManagedFundsQuery,
  useGetManagedFundQuery,
  useOpenManagedFundMutation,
  useChangeManagedFundMutation,
  useCloseManagedFundMutation,
  useReopenManagedFundMutation,
  useOpenFundAccountMutation,
  useGetFundValuationsQuery,
  useGetFundValuationQuery,
  useSetUpFundUnitMutation,
  useGetUnitPricesQuery,
  useGetUnitPriceQuery,
  useDecideUnitPriceMutation,
  useGetUnitRegisterQuery,
  useGetUnitRegisterLinesQuery,
  useGetPricingSettingsQuery,
  useGetPricingSettingsRowQuery,
  useAddPricingSettingsMutation,
  useChangePricingSettingsMutation,
  useRemovePricingSettingsMutation,
} = managedFundsApi;

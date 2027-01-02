import type { TradeDocument } from "@/features/reports/reportsApi";
import { query } from "@/features/managedFunds/managedFundsApi";
import { api } from "@/shared/api/api";
import type { PagedList } from "@/shared/types/page";

/** fund-income R21: the day whose income is not worked out, and the Instruments that nobody classified for its tax year. */
export type FundIncomeWait = { date: string; instruments: { instrumentId: string; symbol: string; name: string }[] };

/** fund-income R28: a dividend that became known after the income of the last PIE day was stored, so that no day counts it. */
export type UncountedDividend = {
  corporateActionId: string;
  instrumentId: string;
  symbol: string;
  name: string;
  accountId: string;
  accountName: string;
  exDay: string;
  /** Of the three amounts. */
  currency: string;
  grossAmount: number;
  imputationCredit: number;
  foreignTax: number;
};

/** fund-income R28: the tax settings of a fund. The fields of its later cuts are not read here. */
export type FundTaxSettings = {
  id: string;
  multiRatePieFrom: string;
  /** `InEffect` or `Pending`. */
  state: string;
  attributionPeriod: string;
  calculationOption: string;
  incomeThrough: string | null;
  waitingFor: FundIncomeWait | null;
  /** Empty for a fund with no last PIE day, and until the income of that day is worked out. */
  uncountedDividends: UncountedDividend[];
  statedBy: { id: string; name: string };
  statedAt: string;
  /** fund-limits R24, R34: the last day for which the firm states the fund as one, null without one, and who stated that day. */
  multiRatePieTo: string | null;
  lastDayStatedBy: { id: string; name: string } | null;
  lastDayStatedAt: string | null;
  /** Whether that day has passed. The settings cannot be written again then. */
  ended: boolean;
  /** fund-tax-statements R7: the nine digits, or null while none is set. */
  irdNumber: string | null;
  rowVersion: string;
};

/** fund-income R29: a day as a list item has it, in NZD. */
export type FundIncomeSummary = {
  date: string;
  taxYear: number;
  assessableIncome: number;
  deductions: number;
  /** Below 0 on a day with a tax loss. */
  taxableAmount: number;
  notIncomeAmount: number;
  imputationCredits: number;
  foreignTaxCredits: number;
  complete: boolean;
  incompleteLines: number;
};

/** fund-income R30: a line with the fields of its kind. The server leaves out a field of another kind, and one that has no figure;
 * `reason`, the account, `sourceAmount`, `fx` and `amount` are always there. */
export type FundIncomeLine = {
  kind: string;
  status: string;
  reason: string | null;
  /** Null on a charge of the fund, which is on no account. */
  accountId: string | null;
  accountName: string | null;
  instrumentId?: string;
  symbol?: string;
  name?: string;
  treatment?: string;
  quantity?: number;
  /** The day before, whose stored valuation a Holding line read. */
  valuationDate?: string;
  corporateActionId?: string;
  exDay?: string;
  transactionId?: string;
  bookedAt?: string;
  fundExpenseId?: string;
  fundExpenseName?: string;
  /** Of `sourceAmount` and `grossAmount`. */
  currency: string;
  sourceAmount: number | null;
  fx: { rate: number; date: string; source: string } | null;
  grossAmount?: number;
  imputationCredit?: number;
  foreignTax?: number;
  openingValue?: number;
  fairDividendRate?: number;
  /** In NZD. Null on a line that is not worked out. */
  amount: number | null;
};

/** fund-income R30: one day with its lines, in the order of the server. */
export type FundIncome = FundIncomeSummary & { managedFundId: string; daysInTaxYear: number; workedOutAt: string; lines: FundIncomeLine[] };

/** fund-tax R39: a fund attribution as a list item has it, in NZD. */
export type FundAttributionSummary = {
  date: string;
  taxYear: number;
  unitsOnIssue: number;
  taxableAmount: number;
  attributedAmount: number;
  unattributedAmount: number;
  imputationCredits: number;
  foreignTaxCredits: number;
  lineCount: number;
  complete: boolean;
};

/** fund-tax R39: the attribution of one day. */
export type FundAttribution = FundAttributionSummary & { managedFundId: string; fundIncomeDate: string; attributedAt: string };

/** fund-tax R39: the part of one Account in the attribution of a day. */
export type FundAttributionLine = {
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  units: number;
  amount: number;
  imputationCredit: number;
  foreignTaxCredit: number;
};

/** fund-tax R40: a fund tax quarter as a list item has it. */
export type FundTaxQuarterSummary = {
  id: string;
  taxYear: number;
  quarter: number;
  from: string;
  to: string;
  status: string;
  complete: boolean;
  lineCount: number;
  attributedAmount: number;
  /** Null until the quarter is applied. Below 0 for a refund. */
  taxPayable: number | null;
  appliedDay: string | null;
  paymentStatus: string;
  /** The size of what is left of `taxPayable`. Null until the quarter is applied. */
  outstanding: number | null;
  /** The last day of the month after the quarter, and of the second month after it. */
  paymentDueOn: string;
  adjustmentDueOn: string;
  rowVersion: string;
};

/** fund-tax R29, R40, R46: a line of the bank that settled some of a quarter. No amount has a sign but `difference`. */
export type FundTaxPaymentRecord = {
  id: string;
  /** What it settled of this quarter. */
  amount: number;
  statementLineId: string;
  transactionId: string;
  lineAmount: number;
  /** Above 0 the fund paid more, or received less, than what was settled. */
  difference: number;
  differenceReason: string | null;
  quarterCount: number;
  recordedBy: { id: string; name: string };
  recordedAt: string;
};

/** fund-tax R40, §8.1: a fund tax quarter as its page reads it. The counts and the units are null until it is applied. What is outstanding
 * is in its `payment`. */
export type FundTaxQuarter = Omit<FundTaxQuarterSummary, "outstanding"> & {
  managedFundId: string;
  incompleteDays: string[];
  release: { reason: string; by: { id: string; name: string }; at: string } | null;
  currency: string;
  totals: {
    zeroRated: number | null;
    exited: number | null;
    unitsCancelledLines: number | null;
    unitsIssuedLines: number | null;
    nothingToAdjust: number | null;
    unitsCancelled: number | null;
    unitsIssued: number | null;
    tax: number;
    foreignTaxCreditsUsed: number;
    imputationCreditsUsed: number;
  };
  price: number | null;
  appliedAt: string | null;
  /** Everything but `status` is null when there is nothing to pay. `amount` has no sign: `direction` says which way it goes. */
  payment: {
    status: string;
    amount: number | null;
    direction: string | null;
    outstanding: number | null;
    /** When nothing was outstanding any more. */
    recordedAt: string | null;
    /** The oldest first. */
    records: FundTaxPaymentRecord[];
    statementLineId?: string | null;
    transactionId?: string | null;
    recordedBy?: { id: string; name: string } | null;
  };
  workedOutAt: string;
  /** The steps it takes now, the same for every role. */
  allowed: string[];
};

/** fund-tax R40, §8.1: the tax of one Account for a quarter. The fields from `outcome` on are null until the quarter is applied. */
export type FundTaxLine = {
  id: string;
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  attributedAmount: number;
  ratePercent: number;
  rateBasis: string;
  tax: number;
  foreignTaxCredits: number;
  foreignTaxCreditsBroughtForward: number;
  foreignTaxCreditsUsed: number;
  foreignTaxCreditsCarriedForward: number;
  foreignTaxCreditsForfeited: number;
  imputationCredits: number;
  imputationCreditsUsed: number;
  netTax: number;
  outcome: string | null;
  appliedRatePercent: number | null;
  price: number | null;
  heldBefore: number | null;
  units: number | null;
  amount: number | null;
  transactionId: string | null;
  appliedAt: string | null;
  /** fund-tax-statements R25: the Fund Exit Notice of a line that is `Exited`, or null. */
  documents: { exitNotice: TradeDocument | null };
};

/** fund-tax R38: an Account that holds units, with what decides the rate of a quarter that ended today. */
export type UnitHolderTax = {
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  /** Null for a Customer with no due diligence record. */
  kindOfHolder: string | null;
  units: number;
  taxResidency: string;
  irdNumberHeld: boolean;
  becameUnitHolderOn: string;
  irdNumberDueBy: string;
  irdNumberOverdue: boolean;
  investorRate: { ratePercent: number; notifiedOn: string } | null;
  fundTaxRate: { ratePercent: number; basis: string };
  /** fund-tax-statements R45: whether a rate was notified in the tax year of today, and the day of the last notice in any year. */
  rateNotifiedInTaxYear: boolean;
  rateLastNotifiedOn: string | null;
  irdNumberStored: boolean;
};

/** fund-tax R41: a tax line as its Account reads it. Only a quarter that is applied is in the list. */
export type AccountFundTaxLine = FundTaxLine & {
  managedFundId: string;
  managedFundName: string;
  symbol: string;
  taxYear: number;
  quarter: number;
  from: string;
  to: string;
};

/** fund-tax-statements R47: a tax year of the fund as the list has it, with the figures of its applied quarters. */
export type FundTaxYearSummary = {
  taxYear: number;
  from: string;
  to: string;
  /** The last day of the latest applied quarter. Null while none is applied. */
  through: string | null;
  final: boolean;
  /** False when a quarter of the year was held and released. */
  complete: boolean;
  certificateCount: number;
  totalIncome: number;
  taxPaid: number;
  holdersWithoutIrdNumber: number;
};

/** fund-tax-statements R27 to R29, R46: an applied quarter under the names of Inland Revenue's periodic return. */
export type QuarterReturn = {
  fundTaxQuarterId: string;
  fundIrdNumber: string | null;
  taxYear: number;
  quarter: number;
  from: string;
  periodEnd: string;
  currency: string;
  /** False when the quarter was held and released; `incompleteDays` are its days then. */
  complete: boolean;
  incompleteDays: string[];
  totalInvestmentAssetValue: number;
  grossIncome: number;
  deductibleExpenses: number;
  netIncome: number;
  combinedIncome: number;
  taxableIncome: number;
  taxableLoss: number;
  /** To the cent. `unattributedAmount` is the same with 8 decimals. */
  incomeNotAttributed: number;
  unattributedAmount: number;
  incomeOfExitedInvestors: number;
  totalIncomeToAttribute: number;
  totalLossToAttribute: number;
  attributed: Record<"zero" | "low" | "mid" | "top", { income: number; loss: number }>;
  taxLiability: number;
  exitedInvestorsTaxPayment: number;
  netTaxLiability: number;
  foreignTaxCredit: number;
  imputationCredit: number;
  taxPayable: number;
  /** The last day of the month after the quarter: the day of its payment too. */
  returnDueOn: string;
};

/** fund-tax-statements R11: what was taxed below the highest rate of a year. */
export type TaxAtLowerRates = { attributedIncome: number; netTax: number; creditsAttributed: number };

/** fund-tax-statements R30, R47: a tax year of the fund, under the names of Inland Revenue's annual reconciliation. */
export type FundTaxYear = FundTaxYearSummary & {
  managedFundId: string;
  /** In full, or null while none is stored. */
  fundIrdNumber: string | null;
  /** 31 March, or the last day that the fund has in the year. */
  periodEnd: string;
  currency: string;
  /** 15 May and 31 May after the tax year. */
  informationDueOn: string;
  statementsDueOn: string;
  quarters: { id: string; quarter: number; from: string; to: string; status: string }[];
  totalTaxCreditsUsed: number;
  lowerRates: TaxAtLowerRates;
  zeroRatedIncome: number;
  zeroRatedForeignTaxCredits: number;
  zeroRatedImputationCredits: number;
  exitedInvestorsTaxPayment: number;
};

/** fund-tax-statements R10, R11, R49: the tax of one Account in one fund for a tax year. */
export type UnitHolderTaxSummary = {
  managedFundId: string;
  managedFundName: string;
  symbol: string;
  accountId: string;
  accountName: string;
  customerId: string;
  customerName: string;
  taxYear: number;
  certificateReference: string;
  through: string;
  final: boolean;
  /** Below 0 for a loss. */
  attributedIncome: number;
  grossTax: number;
  foreignTaxCreditsUsed: number;
  imputationCreditsUsed: number;
  creditsUsed: number;
  /** Above 0: paid for the unit holder. Below 0: credited to them. */
  netTax: number;
  foreignTaxCreditsNotUsed: number;
  zeroRatedIncome: number;
  zeroRatedForeignTaxCredits: number;
  zeroRatedImputationCredits: number;
  exitPayment: number;
  unitsCancelled: number;
  unitsIssued: number;
  rateAtYearEnd: number;
  rateChanged: boolean;
  byRate: { ratePercent: number; attributedIncome: number; grossTax: number; creditsUsed: number; netTax: number }[];
  /** Null for one who was taxed at one rate, or not at all. */
  lowerRates: TaxAtLowerRates | null;
};

/** fund-tax-statements R49: the tax summary as its Account reads it, with the tax lines it sums, oldest first. */
export type AccountFundTaxSummary = UnitHolderTaxSummary & { lines: AccountFundTaxLine[] };

/** fund-tax-statements R42: the part of the tax year read of a Customer that is of managed funds. */
export type CustomerFundTaxYear = { summaries: UnitHolderTaxSummary[]; notices: { notice: string; managedFundId: string }[] };

/** fund-tax-statements R12: a unit holder as a certificate names them, read now, with the IRD number masked. */
export type CertificateHolder = {
  name: string;
  irdNumber: string | null;
  dateOfBirth: string | null;
  address: string[];
  country: string | null;
  email: string;
  /** What a certificate would lack: `IrdNumber`, `Address`, `DateOfBirth`. */
  missing: string[];
};

export type FundTaxYearUnitHolder = UnitHolderTaxSummary & { holder: CertificateHolder };

/** fund-tax-statements R39: the record that a file was made. It does not say what was done with the file. */
export type InlandRevenueFile = {
  id: string;
  kind: string;
  taxYear: number;
  /** Null for a file of a tax year. */
  quarter: number | null;
  periodEnd: string;
  lines: number;
  investorNumbersMissing: number;
  sha256: string;
  madeBy: { id: string; name: string };
  madeAt: string;
};

/** The filters of a list by the day, as the address has them: the server says what is wrong with one. */
type DayFilters = { from?: string; to?: string; taxYear?: string; complete?: string };

/** fund-income R5: the day that the firm states. An empty one is null, which the server refuses at its field. */
type StatedDay = { multiRatePieFrom: string | null };

const base = (fundId: string) => `/managed-funds/${fundId}`;

// Every read has the tag of the fund: a write of the tax settings moves the `rowVersion` of the fund too (fund-income R5), so the
// fund and the settings are both read again after it.
export const fundTaxApi = api.injectEndpoints({
  endpoints: (builder) => ({
    getFundTaxSettings: builder.query<FundTaxSettings, string>({
      query: (fundId) => `${base(fundId)}/tax-settings`,
      providesTags: ["ManagedFund"],
    }),
    getFundIncomes: builder.query<PagedList<FundIncomeSummary>, { fundId: string; page: number; pageSize: number } & DayFilters>({
      query: ({ fundId, ...args }) => `${base(fundId)}/income${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundIncome: builder.query<FundIncome, { fundId: string; date: string }>({
      query: ({ fundId, date }) => `${base(fundId)}/income/${date}`,
      providesTags: ["ManagedFund"],
    }),
    getFundAttributions: builder.query<PagedList<FundAttributionSummary>, { fundId: string; page: number; pageSize: number } & DayFilters>({
      query: ({ fundId, ...args }) => `${base(fundId)}/attributions${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundAttribution: builder.query<FundAttribution, { fundId: string; date: string }>({
      query: ({ fundId, date }) => `${base(fundId)}/attributions/${date}`,
      providesTags: ["ManagedFund"],
    }),
    getFundAttributionLines: builder.query<
      PagedList<FundAttributionLine>,
      { fundId: string; date: string; accountId?: string; page: number; pageSize: number }
    >({
      query: ({ fundId, date, ...args }) => `${base(fundId)}/attributions/${date}/lines${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundTaxQuarters: builder.query<
      PagedList<FundTaxQuarterSummary>,
      { fundId: string; status?: string; taxYear?: string; open?: boolean; page?: number; pageSize: number }
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/tax-quarters${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundTaxQuarter: builder.query<FundTaxQuarter, { fundId: string; quarterId: string }>({
      query: ({ fundId, quarterId }) => `${base(fundId)}/tax-quarters/${quarterId}`,
      providesTags: ["ManagedFund"],
    }),
    getFundTaxLines: builder.query<
      PagedList<FundTaxLine>,
      { fundId: string; quarterId: string; accountId?: string; outcome?: string; basis?: string; page: number; pageSize: number }
    >({
      query: ({ fundId, quarterId, ...args }) => `${base(fundId)}/tax-quarters/${quarterId}/lines${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getUnitHolderTax: builder.query<
      PagedList<UnitHolderTax>,
      {
        fundId: string;
        basis?: string;
        irdNumberOverdue?: boolean;
        // "true", "false" or empty: a `false` of its own would not be sent, and here it is a filter.
        rateNotifiedInTaxYear?: string;
        irdNumberHeld?: string;
        irdNumberStored?: string;
        page: number;
        pageSize: number;
      }
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/unit-holder-tax-details${query(args)}`,
      // A notice, and a change of the tax details of a Customer, move the rate of a quarter.
      providesTags: (result) => ["ManagedFund", ...(result?.items ?? []).map(({ customerId }) => ({ type: "TaxProfile" as const, id: customerId }))],
    }),
    getAccountFundTaxLines: builder.query<PagedList<AccountFundTaxLine>, { accountId: string; page?: number; pageSize: number }>({
      query: ({ accountId, ...args }) => `/accounts/${accountId}/fund-tax-lines${query(args)}`,
      providesTags: (_result, _error, { accountId }) => ["ManagedFund", { type: "Account", id: accountId }],
    }),
    getFundTaxYears: builder.query<PagedList<FundTaxYearSummary>, { fundId: string; page?: number; pageSize: number }>({
      query: ({ fundId, ...args }) => `${base(fundId)}/tax-years${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    // fund-tax-statements R46: only an applied quarter has one. Another answers 404.
    getQuarterReturn: builder.query<QuarterReturn, { fundId: string; quarterId: string }>({
      query: ({ fundId, quarterId }) => `${base(fundId)}/tax-quarters/${quarterId}/return`,
      providesTags: ["ManagedFund"],
    }),
    getFundTaxYear: builder.query<FundTaxYear, { fundId: string; taxYear: string }>({
      query: ({ fundId, taxYear }) => `${base(fundId)}/tax-years/${encodeURIComponent(taxYear)}`,
      providesTags: ["ManagedFund"],
    }),
    getFundTaxYearUnitHolders: builder.query<
      PagedList<FundTaxYearUnitHolder>,
      { fundId: string; taxYear: number; accountId?: string; missing?: string; page: number; pageSize: number }
    >({
      query: ({ fundId, taxYear, ...args }) => `${base(fundId)}/tax-years/${taxYear}/unit-holders${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    getAccountFundTaxSummaries: builder.query<PagedList<AccountFundTaxSummary>, { accountId: string; page: number; pageSize: number }>({
      query: ({ accountId, ...args }) => `/accounts/${accountId}/fund-tax-summaries${query(args)}`,
      providesTags: ["ManagedFund"],
    }),
    // The read works out the whole tax year of the Customer, and the portal keeps the one part that it shows. It has no tag: it is sent
    // when a person asks, and never because something else was written.
    getCustomerFundTaxYear: builder.query<CustomerFundTaxYear, { customerId: string; taxYear: string }>({
      query: ({ customerId, taxYear }) => `/users/customers/${customerId}/tax-years/${taxYear}`,
      transformResponse: ({ managedFundTax }: { managedFundTax: CustomerFundTaxYear }) => managedFundTax,
    }),
    // A tag of its own: a file that is made changes this list and nothing else of the fund.
    getInlandRevenueFiles: builder.query<
      PagedList<InlandRevenueFile>,
      { fundId: string; kind?: string; taxYear?: string; page: number; pageSize: number }
    >({
      query: ({ fundId, ...args }) => `${base(fundId)}/inland-revenue-files${query(args)}`,
      providesTags: ["InlandRevenueFile"],
    }),
    // fund-tax R18. The quarter, and the count of the open ones on the fund, are read again.
    releaseFundTaxQuarter: builder.mutation<void, { fundId: string; quarterId: string; body: { reason: string; rowVersion: string } }>({
      query: ({ fundId, quarterId, body }) => ({ url: `${base(fundId)}/tax-quarters/${quarterId}/release`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    // fund-tax-statements R24. It asks for a run of the report for each line that has no notice; a notice shows on its line.
    makeExitNotices: builder.mutation<void, { fundId: string; quarterId: string }>({
      query: ({ fundId, quarterId }) => ({ url: `${base(fundId)}/tax-quarters/${quarterId}/exit-notices`, method: "POST" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    // fund-tax R29. It posts a Transaction on the account of the fund and matches the line of the bank.
    recordFundTaxPayment: builder.mutation<void, { fundId: string; quarterId: string; body: { statementLineId: string; rowVersion: string } }>({
      query: ({ fundId, quarterId, body }) => ({ url: `${base(fundId)}/tax-quarters/${quarterId}/record-payment`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund", "StatementLine", "Transaction", "Account"]),
    }),
    stateFundTaxSettings: builder.mutation<{ id: string }, { fundId: string; body: StatedDay }>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/tax-settings`, method: "POST", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    changeFundTaxSettings: builder.mutation<void, { fundId: string; body: StatedDay & { rowVersion: string } }>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/tax-settings`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    // fund-tax-statements R7: a route of its own, which the state of the settings and of the fund does not refuse. Null removes it.
    setFundIrdNumber: builder.mutation<void, { fundId: string; body: { irdNumber: string | null; rowVersion: string } }>({
      query: ({ fundId, body }) => ({ url: `${base(fundId)}/tax-settings/ird-number`, method: "PUT", body }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
    removeFundTaxSettings: builder.mutation<void, string>({
      query: (fundId) => ({ url: `${base(fundId)}/tax-settings`, method: "DELETE" }),
      invalidatesTags: (_result, error) => (error ? [] : ["ManagedFund"]),
    }),
  }),
});

export const {
  useGetFundTaxSettingsQuery,
  useGetFundIncomesQuery,
  useGetFundIncomeQuery,
  useGetFundAttributionsQuery,
  useGetFundAttributionQuery,
  useGetFundAttributionLinesQuery,
  useGetFundTaxQuartersQuery,
  useGetFundTaxQuarterQuery,
  useGetFundTaxLinesQuery,
  useGetUnitHolderTaxQuery,
  useGetAccountFundTaxLinesQuery,
  useGetQuarterReturnQuery,
  useGetFundTaxYearsQuery,
  useGetFundTaxYearQuery,
  useGetFundTaxYearUnitHoldersQuery,
  useLazyGetCustomerFundTaxYearQuery,
  useGetAccountFundTaxSummariesQuery,
  useGetInlandRevenueFilesQuery,
  useReleaseFundTaxQuarterMutation,
  useMakeExitNoticesMutation,
  useRecordFundTaxPaymentMutation,
  useStateFundTaxSettingsMutation,
  useChangeFundTaxSettingsMutation,
  useRemoveFundTaxSettingsMutation,
  useSetFundIrdNumberMutation,
} = fundTaxApi;

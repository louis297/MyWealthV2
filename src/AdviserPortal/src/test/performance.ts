import type {
  AccountPerformance,
  CustomerPerformance,
  CustomerPerformanceDay,
  PerformanceDay,
} from "@/features/performance/performanceApi";

// account-performance §1.1 and §8.1: the worked example of a Custodial account in NZD, created on 2026-04-01 and
// valued through 2026-05-05. The answer of `GET /accounts/{id}/performance` with every one of its 33 days.

export const exampleAccountId = "a1a1a1a1-0000-4000-8000-000000000001";

/** date, value, complete, money in, money out, advisory fee, contributed, status, net index, gross index. */
type Row = [string, number, boolean, number, number, number, number, PerformanceDay["status"], number | null, number | null];

const rows: Row[] = [
  ["2026-04-03", 100000, true, 100000, 0, 0, 100000, "Daily", 1, 1],
  ["2026-04-04", 100000, true, 0, 0, 0, 100000, "Daily", 1, 1],
  ["2026-04-05", 100000, true, 0, 0, 0, 100000, "Daily", 1, 1],
  ["2026-04-06", 100250, true, 0, 0, 0, 100000, "Daily", 1.0025, 1.0025],
  ["2026-04-07", 100850, true, 0, 0, 0, 100000, "Daily", 1.0085, 1.0085],
  ["2026-04-08", 105450, true, 5000, 0, 0, 105000, "Daily", 1.0046889466, 1.0046889466],
  ["2026-04-09", 101050, true, 0, 5000, 0, 100000, "Daily", 1.0104055266, 1.0104055266],
  ["2026-04-10", 126550, true, 25500, 0, 0, 125500, "Daily", 1.0104055266, 1.0104055266],
  ["2026-04-11", 126550, true, 0, 0, 0, 125500, "Daily", 1.0104055266, 1.0104055266],
  ["2026-04-12", 126550, true, 0, 0, 0, 125500, "Daily", 1.0104055266, 1.0104055266],
  ["2026-04-13", 127290, true, 0, 0, 0, 125500, "Daily", 1.0163138639, 1.0163138639],
  ["2026-04-14", 127242, true, 0, 0, 0, 125500, "Daily", 1.0159306204, 1.0159306204],
  ["2026-04-15", 127642, true, 0, 0, 0, 125500, "Daily", 1.0191243163, 1.0191243163],
  ["2026-04-16", 127842, true, 0, 0, 0, 125500, "Daily", 1.0207211643, 1.0207211643],
  ["2026-04-17", 128042, true, 0, 0, 0, 125500, "Daily", 1.0223180122, 1.0223180122],
  ["2026-04-18", 102050, false, 0, 0, 0, 125500, "Incomplete", null, null],
  ["2026-04-19", 102050, false, 0, 0, 0, 125500, "Incomplete", null, null],
  ["2026-04-20", 92250, false, 0, 10000, 0, 115500, "Incomplete", null, null],
  ["2026-04-21", 117478, true, 0, 0, 0, 115500, "Bridged", 1.0177252277, 1.0177252277],
  ["2026-04-22", 117850, true, 0, 0, 0, 115500, "Daily", 1.0209479058, 1.0209479058],
  ["2026-04-23", 117890, true, 0, 132, 0, 115368, "Daily", 1.0224379613, 1.0224379613],
  ["2026-04-24", 118414, true, 0, 0, 0, 115368, "Daily", 1.0269825154, 1.0269825154],
  ["2026-04-25", 118414, true, 0, 0, 0, 115368, "Daily", 1.0269825154, 1.0269825154],
  ["2026-04-26", 118414, true, 0, 0, 0, 115368, "Daily", 1.0269825154, 1.0269825154],
  ["2026-04-27", 118987, true, 0, 0, 0, 115368, "Daily", 1.0319520375, 1.0319520375],
  ["2026-04-28", 118787, true, 0, 0, 0, 115368, "Daily", 1.0302174748, 1.0302174748],
  ["2026-04-29", 119360, true, 0, 0, 0, 115368, "Daily", 1.0351869969, 1.0351869969],
  ["2026-04-30", 119560, true, 0, 0, 0, 115368, "Daily", 1.0369215595, 1.0369215595],
  ["2026-05-01", 119933, true, 0, 0, 0, 115368, "Daily", 1.0401565189, 1.0401565189],
  ["2026-05-02", 119866.8, true, 0, 0, 66.2, 115368, "Daily", 1.0395823786, 1.0401565189],
  ["2026-05-03", 119866.8, true, 0, 0, 0, 115368, "Daily", 1.0395823786, 1.0401565189],
  ["2026-05-04", 120395.8, true, 0, 0, 0, 115368, "Daily", 1.0441702968, 1.0447469709],
  ["2026-05-05", 120369.8, true, 0, 0, 0, 115368, "Daily", 1.0439448036, 1.0445213532],
];

/** The 33 days of §1.1 as the read sends them. Factors are not used by a page and are left null. */
export function exampleDays(): PerformanceDay[] {
  return rows.map(([date, value, complete, moneyIn, moneyOut, advisoryFee, contributed, status, index, grossIndex]) => ({
    date,
    value,
    complete,
    moneyIn,
    moneyOut,
    advisoryFee,
    contributed,
    status,
    factor: null,
    grossFactor: null,
    index,
    grossIndex,
  }));
}

/** `GET /accounts/{id}/performance` of §8.1, with every day of §1.1. */
export function exampleAccountPerformance(): AccountPerformance {
  return {
    accountId: exampleAccountId,
    currency: "NZD",
    status: "Ok",
    from: "2026-04-03",
    to: "2026-05-05",
    dayCount: 33,
    firstDay: "2026-04-01",
    valuedThrough: "2026-05-05",
    startValue: 0,
    endValue: 120369.8,
    amounts: {
      moneyIn: 130500,
      moneyOut: 15132,
      withholdingTax: 132,
      advisoryFees: 66.2,
      tradeFees: 150,
      income: 400,
      foreignTax: 0,
      gain: 5001.8,
      gainBeforeAdvisoryFees: 5068,
    },
    timeWeighted: {
      status: "Ok",
      approximate: true,
      bridgedDays: 3,
      noCapitalDays: 0,
      unlinkedGain: 0,
      net: { returnPercent: 4.3945, annualisedPercent: null },
      gross: { returnPercent: 4.4521, annualisedPercent: null },
    },
    moneyWeighted: {
      net: { status: "Ok", returnPercent: 4.3206, annualisedPercent: null },
      gross: { status: "Ok", returnPercent: 4.378, annualisedPercent: null },
    },
    months: [
      {
        month: "2026-04",
        from: "2026-04-03",
        to: "2026-04-30",
        dayCount: 28,
        through: "2026-04-30",
        endValue: 119560,
        moneyIn: 130500,
        moneyOut: 15132,
        advisoryFees: 0,
        approximate: true,
        net: { returnPercent: 3.6922, toDatePercent: 3.6922 },
        gross: { returnPercent: 3.6922, toDatePercent: 3.6922 },
      },
      {
        month: "2026-05",
        from: "2026-05-01",
        to: "2026-05-05",
        dayCount: 5,
        through: "2026-05-05",
        endValue: 120369.8,
        moneyIn: 0,
        moneyOut: 0,
        advisoryFees: 66.2,
        approximate: false,
        net: { returnPercent: 0.6773, toDatePercent: 4.3945 },
        gross: { returnPercent: 0.7329, toDatePercent: 4.4521 },
      },
    ],
    flows: [
      flow("2026-04-03", "TransferIn", "Flow", 100000),
      flow("2026-04-08", "TransferIn", "Flow", 5000),
      flow("2026-04-09", "Reversal", "Flow", -5000),
      { ...flow("2026-04-10", "StockIn", "Flow", 25500), instrumentId: "b0b0b0b0-0000-4000-8000-000000000002", quantity: 100, valuedFrom: "StoredValuation" },
      flow("2026-04-20", "TransferOut", "Flow", -10000),
      flow("2026-04-23", "Dividend", "WithholdingTax", -132),
      flow("2026-05-02", "Fee", "AdvisoryFee", -66.2),
    ],
    days: exampleDays(),
  };
}

function flow(date: string, type: string, effect: AccountPerformance["flows"][number]["effect"], amount: number) {
  return {
    date,
    transactionId: `7e7e7e7e-0000-4000-8000-${date.replaceAll("-", "").padStart(12, "0")}`,
    type,
    effect,
    amount,
    instrumentId: null,
    quantity: null,
    valuedFrom: null,
  };
}

/** §8.1, `?from=2026-04-21`: the opening day, 20 April, is incomplete; the days are those of the answer. */
export function openingIncompletePerformance(): AccountPerformance {
  const example = exampleAccountPerformance();
  return {
    ...example,
    from: "2026-04-21",
    dayCount: 15,
    startValue: null,
    amounts: {
      ...example.amounts!,
      moneyIn: 0,
      moneyOut: 132,
      withholdingTax: 132,
      gain: null,
      gainBeforeAdvisoryFees: null,
    },
    timeWeighted: {
      status: "OpeningIncomplete",
      approximate: false,
      bridgedDays: 0,
      noCapitalDays: 0,
      unlinkedGain: null,
      net: { returnPercent: null, annualisedPercent: null },
      gross: { returnPercent: null, annualisedPercent: null },
    },
    moneyWeighted: {
      net: { status: "OpeningIncomplete", returnPercent: null, annualisedPercent: null },
      gross: { status: "OpeningIncomplete", returnPercent: null, annualisedPercent: null },
    },
    months: [],
    flows: example.flows.filter((item) => item.date >= "2026-04-21"),
    days: exampleDays()
      .filter((day) => day.date >= "2026-04-21")
      .map((day) => ({ ...day, contributed: null, index: null, grossIndex: null })),
  };
}

// customer-performance §1.1 and §8.1: a Customer with N1 in NZD and U1 in USD at a Tenant whose reporting currency is
// NZD, valued through 2026-07-05. The answer of `GET /users/customers/{id}/performance` with every one of its 21 days.

export const exampleN1 = "a1a1a1a1-0000-4000-8000-000000000011";
export const exampleU1 = "a1a1a1a1-0000-4000-8000-000000000021";

/** date, N1 stored, U1 stored, rate of the day or null when too old, value, money in, money out, fee, contributed, status, index, gross index. */
type CustomerRow = [string, number, number | null, number | null, number, number, number, number, number, PerformanceDay["status"], number | null, number | null];

const customerRows: CustomerRow[] = [
  ["2026-06-15", 60000, null, null, 60000, 60000, 0, 0, 60000, "Daily", 1, 1],
  ["2026-06-16", 59970, null, null, 59970, 0, 0, 0, 60000, "Daily", 0.9995, 0.9995],
  ["2026-06-17", 60170, 0, 1.715, 60170, 0, 0, 0, 60000, "Daily", 1.0028333333, 1.0028333333],
  ["2026-06-18", 43070, 9860, 1.72, 60029.2, 0, 0, 0, 60000, "Daily", 1.0004866666, 1.0004866666],
  ["2026-06-19", 43270, 9850, 1.725, 60261.25, 0, 0, 0, 60000, "Daily", 1.0043541666, 1.0043541666],
  ["2026-06-20", 43270, 9850, 1.725, 60261.25, 0, 0, 0, 60000, "Daily", 1.0043541666, 1.0043541666],
  ["2026-06-21", 43270, 9850, 1.725, 60261.25, 0, 0, 0, 60000, "Daily", 1.0043541666, 1.0043541666],
  ["2026-06-22", 43370, 11900, 1.73, 63957, 3460, 0, 0, 63460, "Daily", 1.0080699834, 1.0080699834],
  ["2026-06-23", 43170, 11825, 1.728, 63603.6, 0, 0, 0, 63460, "Daily", 1.0024998045, 1.0024998045],
  ["2026-06-24", 43470, 11950, 1.732, 64167.4, 0, 0, 0, 63460, "Daily", 1.0113862416, 1.0113862416],
  ["2026-06-25", 43570, 12000, 1.732, 64354, 0, 0, 0, 63460, "Daily", 1.0143273717, 1.0143273717],
  ["2026-06-26", 43370, 11975, 1.732, 64110.7, 0, 0, 0, 63460, "Daily", 1.0104925541, 1.0104925541],
  ["2026-06-27", 43370, 11975, 1.732, 64110.7, 0, 0, 0, 63460, "Daily", 1.0104925541, 1.0104925541],
  ["2026-06-28", 43370, 11975, 1.732, 64110.7, 0, 0, 0, 63460, "Daily", 1.0104925541, 1.0104925541],
  ["2026-06-29", 38470, 12050, null, 38470, 0, 5000, 0, 58460, "Incomplete", null, null],
  ["2026-06-30", 38670, 12025, null, 38670, 0, 0, 0, 58460, "Incomplete", null, null],
  ["2026-07-01", 38770, 12100, 1.74, 59824, 0, 0, 0, 58460, "Bridged", 1.0223519744, 1.0223519744],
  ["2026-07-02", 38552.25, 12045.76, 1.735, 59451.64, 0, 0, 25.11, 58460, "Daily", 1.0159885921, 1.0164177052],
  ["2026-07-03", 38852.25, 12145.76, 1.738, 59961.58, 0, 0, 0, 58460, "Daily", 1.0247031241, 1.0251359179],
  ["2026-07-04", 38852.25, 12145.76, 1.738, 59961.58, 0, 0, 0, 58460, "Daily", 1.0247031241, 1.0251359179],
  ["2026-07-05", 38852.25, 12145.76, 1.738, 59961.58, 0, 0, 0, 58460, "Daily", 1.0247031241, 1.0251359179],
];

export function exampleCustomerDays(): CustomerPerformanceDay[] {
  return customerRows.map(
    ([date, n1, u1, rate, value, moneyIn, moneyOut, advisoryFee, contributed, status, index, grossIndex]) => {
      const currencies: CustomerPerformanceDay["currencies"] = [
        { currency: "NZD", total: n1, status: "Folded", fx: null, value: n1 },
      ];
      if (u1 !== null) {
        currencies.push(
          rate === null
            ? { currency: "USD", total: u1, status: "StaleRate", fx: { rate: 1.732, date: "2026-06-24", source: "Frankfurter" }, value: null }
            : { currency: "USD", total: u1, status: "Folded", fx: { rate, date, source: "Frankfurter" }, value: Math.round(u1 * rate * 100) / 100 },
        );
      }
      return {
        date,
        value,
        complete: status !== "Incomplete",
        accounts: u1 === null ? 1 : 2,
        incompleteAccounts: 0,
        missingAccounts: 0,
        currencies,
        moneyIn,
        moneyOut,
        advisoryFee,
        contributed,
        status,
        factor: null,
        grossFactor: null,
        index,
        grossIndex,
      };
    },
  );
}

const noAnnual = { annualisedPercent: null };

/** `GET /users/customers/{id}/performance` of §8.1 with no parameter, with every day of §1.1. */
export function exampleCustomerPerformance(customerId: string): CustomerPerformance {
  const flowOf = (
    date: string,
    accountId: string,
    type: string,
    effect: CustomerPerformance["flows"][number]["effect"],
    currency: string,
    amount: number,
    value: number,
  ) => ({
    date,
    transactionId: `7e7e7e7e-0000-4000-8000-${date.replaceAll("-", "").padStart(12, "0")}`,
    accountId,
    type,
    effect,
    currency,
    amount,
    value,
    instrumentId: null,
    quantity: null,
    valuedFrom: null,
  });
  return {
    customerId,
    currency: "NZD",
    status: "Ok",
    from: "2026-06-15",
    to: "2026-07-05",
    dayCount: 21,
    firstDay: "2026-06-15",
    valuedThrough: "2026-07-05",
    startValue: 0,
    endValue: 59961.58,
    amounts: {
      moneyIn: 63460,
      moneyOut: 5000,
      withholdingTax: 0,
      advisoryFees: 25.11,
      tradeFees: 47.25,
      income: 0,
      foreignTax: 0,
      gain: 1501.58,
      gainBeforeAdvisoryFees: 1526.69,
    },
    timeWeighted: {
      status: "Ok",
      approximate: true,
      bridgedDays: 2,
      noCapitalDays: 0,
      unlinkedGain: 0,
      net: { returnPercent: 2.4703, ...noAnnual },
      gross: { returnPercent: 2.5136, ...noAnnual },
    },
    moneyWeighted: {
      net: { status: "Ok", returnPercent: 2.4664, ...noAnnual },
      gross: { status: "Ok", returnPercent: 2.5078, ...noAnnual },
    },
    months: [
      {
        month: "2026-06",
        from: "2026-06-15",
        to: "2026-06-30",
        dayCount: 16,
        through: "2026-06-28",
        endValue: null,
        moneyIn: 63460,
        moneyOut: 5000,
        advisoryFees: 0,
        approximate: true,
        net: { returnPercent: 1.0493, toDatePercent: 1.0493 },
        gross: { returnPercent: 1.0493, toDatePercent: 1.0493 },
      },
      {
        month: "2026-07",
        from: "2026-07-01",
        to: "2026-07-05",
        dayCount: 5,
        through: "2026-07-05",
        endValue: 59961.58,
        moneyIn: 0,
        moneyOut: 0,
        advisoryFees: 25.11,
        approximate: true,
        net: { returnPercent: 1.4063, toDatePercent: 2.4703 },
        gross: { returnPercent: 1.4491, toDatePercent: 2.5136 },
      },
    ],
    accounts: [
      {
        accountId: exampleN1,
        currency: "NZD",
        from: "2026-06-15",
        to: "2026-07-05",
        dayCount: 21,
        startValue: 0,
        endValue: 38852.25,
        amounts: { moneyIn: 60000, moneyOut: 22000, withholdingTax: 0, advisoryFees: 17.75, tradeFees: 30, income: 0, foreignTax: 0, gain: 852.25, gainBeforeAdvisoryFees: 870 },
        timeWeighted: {
          status: "Ok",
          approximate: false,
          bridgedDays: 0,
          noCapitalDays: 0,
          unlinkedGain: 0,
          net: { returnPercent: 2.0505, ...noAnnual },
          gross: { returnPercent: 2.0975, ...noAnnual },
        },
        moneyWeighted: {
          net: { status: "Ok", returnPercent: 1.9005, ...noAnnual },
          gross: { status: "Ok", returnPercent: 1.9401, ...noAnnual },
        },
      },
      {
        accountId: exampleU1,
        currency: "USD",
        from: "2026-06-18",
        to: "2026-07-05",
        dayCount: 18,
        startValue: 0,
        endValue: 12145.76,
        amounts: { moneyIn: 11860, moneyOut: 0, withholdingTax: 0, advisoryFees: 4.24, tradeFees: 10, income: 0, foreignTax: 0, gain: 285.76, gainBeforeAdvisoryFees: 290 },
        timeWeighted: {
          status: "Ok",
          approximate: false,
          bridgedDays: 0,
          noCapitalDays: 0,
          unlinkedGain: 0,
          net: { returnPercent: 2.3919, ...noAnnual },
          gross: { returnPercent: 2.428, ...noAnnual },
        },
        moneyWeighted: {
          net: { status: "Ok", returnPercent: 2.5042, ...noAnnual },
          gross: { status: "Ok", returnPercent: 2.5415, ...noAnnual },
        },
      },
    ],
    flows: [
      flowOf("2026-06-15", exampleN1, "TransferIn", "Flow", "NZD", 60000, 60000),
      flowOf("2026-06-18", exampleN1, "FxConversion", "Internal", "NZD", -17000, -17000),
      flowOf("2026-06-18", exampleU1, "FxConversion", "Internal", "USD", 9860, 16959.2),
      flowOf("2026-06-22", exampleU1, "TransferIn", "Flow", "USD", 2000, 3460),
      flowOf("2026-06-29", exampleN1, "TransferOut", "Flow", "NZD", -5000, -5000),
      flowOf("2026-07-02", exampleN1, "Fee", "AdvisoryFee", "NZD", -17.75, -17.75),
      flowOf("2026-07-02", exampleU1, "Fee", "AdvisoryFee", "USD", -4.24, -7.36),
    ],
    days: exampleCustomerDays(),
  };
}

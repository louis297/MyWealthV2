import type { AccountPerformance, PerformanceDay } from "@/features/performance/performanceApi";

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

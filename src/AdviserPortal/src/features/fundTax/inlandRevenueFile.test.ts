import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { type FileRequest, inlandRevenueFileName, makeInlandRevenueFile } from "@/features/fundTax/inlandRevenueFile";

describe("The name of a file for Inland Revenue (adviser-portal-fund-tax-statements TS13)", () => {
  it.each<[FileRequest["kind"], string, string, string]>([
    ["PeriodicReturn", "EXBF", "2027-12-31", "IR852-EXBF-20271231.csv"],
    ["AnnualReconciliation", "EXBF", "2028-03-31", "IR853-EXBF-20280331.csv"],
    ["InvestorCertificates", "EXBF", "2028-03-31", "IR854-EXBF-20280331.csv"],
    // fund-tax-statements R34: the symbol less what is no letter and no digit, and the last day the fund has in the year.
    ["InvestorCertificates", "EX-B.F 1/ā", "2028-02-15", "IR854-EXBF1-20280215.csv"],
  ])("of the kind %s and the symbol %s is the one the server gives", (kind, symbol, periodEnd, name) => {
    expect(inlandRevenueFileName(kind, symbol, periodEnd)).toBe(name);
  });
});

describe("The call that makes a file (adviser-portal-fund-tax-statements TS12)", () => {
  beforeEach(() => void vi.stubGlobal("fetch", vi.fn()));
  afterEach(() => vi.unstubAllGlobals());

  it("is a call of its own that no cache keeps, and gives the bytes", async () => {
    vi.mocked(fetch).mockResolvedValue(new Response("a,b\r\n", { headers: { "Content-Type": "text/csv; charset=us-ascii" } }));

    const answer = await makeInlandRevenueFile("f-1", { kind: "InvestorCertificates", taxYear: 2028 });

    expect(answer.ok && new TextDecoder().decode(answer.value)).toBe("a,b\r\n");
    expect(vi.mocked(fetch)).toHaveBeenCalledExactlyOnceWith("/api/managed-funds/f-1/inland-revenue-files", {
      method: "POST",
      credentials: "include",
      cache: "no-store",
      headers: { "Content-Type": "application/json", "X-MyWealth-Request": "1", Accept: "text/csv, application/json" },
      body: JSON.stringify({ kind: "InvestorCertificates", taxYear: 2028 }),
    });
  });

  it("gives the status and the messages of a refusal", async () => {
    vi.mocked(fetch).mockResolvedValue(new Response(JSON.stringify({ errors: { TaxYear: ["No."] } }), { status: 400 }));

    expect(await makeInlandRevenueFile("f-1", { kind: "PeriodicReturn", fundTaxQuarterId: "q-1" })).toMatchObject({ ok: false, status: 400, errors: { TaxYear: ["No."] } });
  });
});

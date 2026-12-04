import { describe, expect, it } from "vitest";
import { formatAmount, formatMoney, formatNumber, minorDigits } from "@/shared/format/money";

// customer-portal-look, "Amounts": one formatMoney, with the minor unit of the currency from the browser.

describe("formatMoney", () => {
  it("writes the amount grouped, with the decimal places of its currency, then the code", () => {
    expect(formatMoney(1250, "NZD")).toBe("1,250.00 NZD");
    expect(formatMoney(1250.5, "NZD")).toBe("1,250.50 NZD");
    expect(formatMoney(11510712, "JPY")).toBe("11,510,712 JPY");
    expect(formatMoney(1.5, "KWD")).toBe("1.500 KWD");
    expect(formatMoney(0, "NZD")).toBe("0.00 NZD");
  });

  it("keeps more decimals than the minor unit, up to 4", () => {
    expect(formatMoney(98.5512, "NZD")).toBe("98.5512 NZD");
    expect(formatMoney(98.551234, "NZD")).toBe("98.5512 NZD");
  });

  it("gives a code the browser does not know two decimals", () => {
    expect(minorDigits("XYZ1")).toBe(2);
    expect(formatMoney(5, "XYZ1")).toBe("5.00 XYZ1");
  });

  it("keeps the minus sign of a loss", () => {
    expect(formatMoney(-12.5, "USD")).toBe("-12.50 USD");
  });
});

describe("formatAmount", () => {
  it("writes the number of formatMoney with no code", () => {
    expect(formatAmount(8400, "NZD")).toBe("8,400.00");
    expect(formatAmount(50000, "JPY")).toBe("50,000");
  });
});

describe("formatNumber", () => {
  it("writes a quantity, a price or a rate as sent, grouped", () => {
    expect(formatNumber(1000)).toBe("1,000");
    expect(formatNumber(100.125)).toBe("100.125");
  });
});

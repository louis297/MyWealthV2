import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SIGN_OUT_IN_PROGRESS_KEY, startLogin } from "@/features/session/session";

const bffOrigin = "http://127.0.0.1:5290";

describe("startLogin host", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.unstubAllEnvs();
    vi.stubGlobal("location", {
      origin: "http://localhost:5173",
      pathname: "/customers",
      search: "?page=2",
      assign: vi.fn(),
    });
  });

  afterEach(() => {
    vi.unstubAllEnvs();
    vi.unstubAllGlobals();
  });

  it("sends a Vite document to the BFF origin before /bff/login", () => {
    vi.stubEnv("VITE_BFF_HTTP", bffOrigin);

    startLogin();

    expect(window.location.assign).toHaveBeenCalledOnce();
    expect(window.location.assign).toHaveBeenCalledWith(`${bffOrigin}/customers?page=2`);
    expect(window.location.assign).not.toHaveBeenCalledWith(
      expect.stringContaining("/bff/login"),
    );
  });

  it("assigns /bff/login when the document is already the BFF", () => {
    vi.stubEnv("VITE_BFF_HTTP", `${bffOrigin}/`);
    vi.stubGlobal("location", {
      origin: bffOrigin,
      pathname: "/customers",
      search: "",
      assign: vi.fn(),
    });

    startLogin();

    expect(window.location.assign).toHaveBeenCalledWith("/bff/login?returnUrl=%2Fcustomers");
  });

  it("assigns /bff/login when the BFF origin is not configured", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/profile");

    expect(window.location.assign).toHaveBeenCalledWith("/bff/login?returnUrl=%2Fprofile");
  });

  it("keeps /dashboard as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/dashboard");

    expect(window.location.assign).toHaveBeenCalledWith("/bff/login?returnUrl=%2Fdashboard");
  });

  it("keeps /accounts as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/accounts");

    expect(window.location.assign).toHaveBeenCalledWith("/bff/login?returnUrl=%2Faccounts");
  });

  it("keeps an account detail path as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/accounts/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    expect(window.location.assign).toHaveBeenCalledWith(
      "/bff/login?returnUrl=%2Faccounts%2Fbbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
    );
  });

  it("keeps /reports as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/reports");

    expect(window.location.assign).toHaveBeenCalledWith("/bff/login?returnUrl=%2Freports");
  });

  it.each(["/managed-funds", "/managed-funds/f0f0/unit-prices/2026-12-23", "/managed-funds/f0f0/charges/payments/5e5e", "/managed-funds/f0f0/price-checks/2026-12-23", "/managed-funds/f0f0/pricing-errors/7c1e/edit", "/managed-funds/f0f0/tax/income/2027-10-01", "/managed-funds/f0f0/tax/quarters/q1q1/record-payment", "/managed-funds/f0f0/tax/years", "/managed-funds/f0f0/tax/years/2028", "/accounts/a1a1/fund-tax", "/fund-tax", "/fund-updates", "/fund-updates/f0f0", "/managed-funds/f0f0/fund-updates/2028-03-31", "/fund-limits", "/managed-funds/f0f0/limits/breaches/b1b1/assess", "/dealing-instructions", "/dealing-instructions/d1d1"])("keeps %s as the login return path (managed funds, Routes)", (path) => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin(path);

    expect(window.location.assign).toHaveBeenCalledWith(`/bff/login?returnUrl=${encodeURIComponent(path)}`);
  });

  it("keeps /portfolios as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/portfolios");

    expect(window.location.assign).toHaveBeenCalledWith("/bff/login?returnUrl=%2Fportfolios");
  });

  it("keeps a portfolio detail path as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/portfolios/bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    expect(window.location.assign).toHaveBeenCalledWith(
      "/bff/login?returnUrl=%2Fportfolios%2Fbbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
    );
  });

  it("keeps /transactions as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/transactions");

    expect(window.location.assign).toHaveBeenCalledWith("/bff/login?returnUrl=%2Ftransactions");
  });

  it("keeps a filtered transactions path as the login return path", () => {
    vi.stubEnv("VITE_BFF_HTTP", "");

    startLogin("/transactions?accountId=bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    expect(window.location.assign).toHaveBeenCalledWith(
      "/bff/login?returnUrl=%2Ftransactions%3FaccountId%3Dbbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
    );
  });

  it("does not leave the Vite host while sign-out is in progress", () => {
    vi.stubEnv("VITE_BFF_HTTP", bffOrigin);
    sessionStorage.setItem(SIGN_OUT_IN_PROGRESS_KEY, "1");

    startLogin();

    expect(window.location.assign).not.toHaveBeenCalled();
  });
});

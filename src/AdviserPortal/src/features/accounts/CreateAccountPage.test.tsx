import { configureStore } from "@reduxjs/toolkit";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { Provider } from "react-redux";
import { createMemoryRouter, RouterProvider } from "react-router";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CreateAccountPage } from "@/features/accounts/CreateAccountPage";
import { sessionSlice, setCurrentUser, setTenant, type CurrentUser } from "@/features/session/sessionSlice";
import { api } from "@/shared/api/api";
import { chooseOption, openSelect, pickOption } from "@/test/chooseOption";
import type { Tenant } from "@/shared/types/tenant";
import { formActions, notStandard } from "@/test/fieldWidths";

const customerId = "cccccccccccccccc-cccc-cccc-cccc-cccccccccccc";
const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";

const currencies = [
  { code: "NZD", name: "New Zealand dollar", decimalPlaces: 2, isActive: true },
  { code: "USD", name: "US dollar", decimalPlaces: 2, isActive: true },
];

function user(overrides: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: "11111111-1111-1111-1111-111111111111",
    name: "Pat Admin",
    email: "pat@north.example",
    role: "tenantAdmin",
    status: "active",
    tenantId: "22222222-2222-2222-2222-222222222222",
    tenantCode: "north-advisory",
    adviserId: null,
    rowVersion: "AAAA",
    ...overrides,
  };
}

function tenant(
  allowedCustodyModes: Tenant["allowedCustodyModes"] = ["External", "Custodial"],
  clientMoneyCurrencies: string[] = ["NZD", "USD"],
): Tenant {
  return {
    id: "22222222-2222-2222-2222-222222222222",
    name: "North Advisory",
    code: "north-advisory",
    reportingCurrency: "NZD",
    allowedCustodyModes,
    clientMoneyCurrencies,
    isActive: true,
    rowVersion: "AAAA",
    created: "2026-09-14T00:00:00+00:00",
  };
}

function renderCreate(me: CurrentUser, postResponse?: Response, firm: Tenant | null = tenant()) {
  const store = configureStore({
    reducer: {
      session: sessionSlice.reducer,
      [api.reducerPath]: api.reducer,
    },
    middleware: (getDefault) => getDefault().concat(api.middleware),
  });
  store.dispatch(setCurrentUser(me));
  if (firm) {
    store.dispatch(setTenant(firm));
  }

  const fetchMock = vi.mocked(fetch);
  fetchMock.mockImplementation(async (input) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    const method = input instanceof Request ? input.method : "GET";
    if (url.includes("/currencies") && method === "GET") {
      return new Response(JSON.stringify(currencies), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      });
    }
    if (url.includes("/accounts") && method === "POST") {
      return (
        postResponse ??
        new Response(JSON.stringify({ id: accountId }), {
          status: 201,
          headers: { "Content-Type": "application/json" },
        })
      );
    }
    return new Response("", { status: 404 });
  });

  const router = createMemoryRouter(
    [
      { path: "/customers/:id/accounts/new", element: <CreateAccountPage /> },
      { path: "/accounts/:id", element: <p>account detail</p> },
    ],
    { initialEntries: [`/customers/${customerId}/accounts/new`] },
  );

  render(
    <Provider store={store}>
      <RouterProvider router={router} />
    </Provider>,
  );

  return { fetchMock, router };
}

async function postCall(fetchMock: ReturnType<typeof vi.mocked<typeof fetch>>) {
  const call = fetchMock.mock.calls.find(([input]) => {
    const url = typeof input === "string" ? input : input instanceof Request ? input.url : String(input);
    const method = input instanceof Request ? input.method : "GET";
    return url.includes("/accounts") && method === "POST";
  });
  return call?.[0] as Request;
}

const external = "External — held elsewhere";
const custodial = "Custodial — held on the platform";

async function fillAndSubmit() {
  fireEvent.click(await screen.findByRole("radio", { name: external }));
  await openSelect("Type");
  expect((await screen.findAllByRole("option")).map((option) => option.textContent?.trim())).toEqual([
    "Bank",
    "Cash",
    "Brokerage",
    "Other",
  ]);
  await pickOption("Bank");
  fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Everyday spending" } });
  await chooseOption("Currency", "NZD");
  fireEvent.click(screen.getByRole("button", { name: "Create account" }));
}

describe("CreateAccountPage", () => {
  beforeEach(() => {
    sessionStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
    vi.stubGlobal("location", {
      origin: "http://localhost:3000",
      pathname: `/customers/${customerId}/accounts/new`,
      search: "",
      href: `http://localhost:3000/customers/${customerId}/accounts/new`,
      assign: vi.fn(),
    });
  });

  it("posts the account without tenantId and opens the new account", async () => {
    const { fetchMock, router } = renderCreate(user());

    await fillAndSubmit();

    expect(await screen.findByText("account detail")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/accounts/${accountId}`);

    const request = await postCall(fetchMock);
    const url = new URL(request.url);
    expect(url.origin + url.pathname).toBe("http://localhost:3000/api/accounts");
    expect(url.search).toBe("");
    expect(request.method).toBe("POST");
    expect(request.headers.get("Authorization")).toBeNull();
    expect(request.headers.get("X-MyWealth-Request")).toBe("1");
    expect(request.credentials).toBe("include");
    expect(JSON.parse(await request.clone().text())).toEqual({
      customerId,
      name: "Everyday spending",
      type: "Bank",
      custodyMode: "External",
      currency: "NZD",
    });

    const currenciesCall = fetchMock.mock.calls
      .map(([input]) => input)
      .find((input): input is Request => input instanceof Request && input.url.includes("/currencies"));
    expect(currenciesCall).toBeDefined();
    const currenciesUrl = new URL(currenciesCall!.url);
    expect(currenciesUrl.pathname).toBe("/api/currencies");
    expect(currenciesUrl.searchParams.get("enabledOnly")).toBe("true");
    expect(document.querySelector('input[type="password"]')).toBeNull();
  });

  it("gives the name a long field and the currency a short one, with the action a form-actions (adviser-portal-control-widths CW2, CW5)", async () => {
    renderCreate(user());

    const form = screen.getByRole("button", { name: "Create account" }).closest("form") as HTMLElement;
    expect(notStandard(form)).toEqual({ Name: "long", Currency: "short" });
    expect(formActions(form)).toEqual([["Create account"]]);
  });
  it("omits tenantId for an Adviser", async () => {
    const { fetchMock } = renderCreate(user({ role: "adviser", name: "Sam Reed" }));

    await fillAndSubmit();

    expect(await screen.findByText("account detail")).toBeInTheDocument();
    const request = await postCall(fetchMock);
    const body = JSON.parse(await request.clone().text()) as Record<string, string>;
    expect(body).toEqual({
      customerId,
      name: "Everyday spending",
      type: "Bank",
      custodyMode: "External",
      currency: "NZD",
    });
    expect(body).not.toHaveProperty("tenantId");
  });

  it("offers a required Custody choice with nothing preselected", async () => {
    const { fetchMock } = renderCreate(user());

    const group = await screen.findByRole("radiogroup", { name: "Custody" });
    expect(group).toBeInTheDocument();
    const radios = screen.getAllByRole("radio");
    expect(radios.map((radio) => radio.getAttribute("aria-label") ?? radio.closest("label")?.textContent?.trim())).toEqual([
      external,
      custodial,
    ]);
    radios.forEach((radio) => expect(radio).not.toBeChecked());

    fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Everyday spending" } });
    await chooseOption("Currency", "NZD");
    expect(screen.getByRole("button", { name: "Create account" })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "Create account" }));
    expect(await postCall(fetchMock)).toBeUndefined();

    fireEvent.click(screen.getByRole("radio", { name: external }));
    expect(screen.getByRole("button", { name: "Create account" })).toBeEnabled();
  });

  it("fixes Type to Brokerage for a Custodial account and posts the chosen custody mode", async () => {
    const { fetchMock } = renderCreate(user());

    fireEvent.click(await screen.findByRole("radio", { name: custodial }));

    const type = screen.getByLabelText("Type");
    expect(type).toHaveTextContent("Brokerage");
    expect(type).toHaveAttribute("data-disabled");
    fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Managed portfolio" } });
    await chooseOption("Currency", "USD");
    fireEvent.click(screen.getByRole("button", { name: "Create account" }));

    expect(await screen.findByText("account detail")).toBeInTheDocument();
    const request = await postCall(fetchMock);
    expect(JSON.parse(await request.clone().text())).toEqual({
      customerId,
      name: "Managed portfolio",
      type: "Brokerage",
      custodyMode: "Custodial",
      currency: "USD",
    });
  });

  it("enables Type again when External is chosen after Custodial", async () => {
    renderCreate(user());

    fireEvent.click(await screen.findByRole("radio", { name: custodial }));
    expect(screen.getByLabelText("Type")).toHaveAttribute("data-disabled");
    fireEvent.click(screen.getByRole("radio", { name: external }));

    expect(screen.getByLabelText("Type")).not.toHaveAttribute("data-disabled");
    await chooseOption("Type", "Cash");
    expect(screen.getByLabelText("Type")).toHaveTextContent("Cash");
  });

  it("shows a validation error and stays on the form", async () => {
    renderCreate(
      user(),
      new Response(
        JSON.stringify({ errors: { Currency: ["Currency must be an enabled catalog code."] } }),
        { status: 400, headers: { "Content-Type": "application/json" } },
      ),
    );

    await fillAndSubmit();

    expect(await screen.findByText("Currency must be an enabled catalog code.")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "New account" })).toBeInTheDocument();
    expect(screen.queryByText("account detail")).not.toBeInTheDocument();
  });

  it("shows a disabled-customer detail and stays on the form", async () => {
    renderCreate(
      user(),
      new Response(
        JSON.stringify({
          detail: "Cannot create an account while the customer is disabled. Enable the customer first.",
        }),
        { status: 400, headers: { "Content-Type": "application/json" } },
      ),
    );

    await fillAndSubmit();

    expect(
      await screen.findByText(
        "Cannot create an account while the customer is disabled. Enable the customer first.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "New account" })).toBeInTheDocument();
    expect(screen.queryByText("account detail")).not.toBeInTheDocument();
  });
  describe("the firm's allowed custody modes (D21)", () => {
    it("offers External alone, already selected, with Type enabled, and posts External", async () => {
      const { fetchMock } = renderCreate(user(), undefined, tenant(["External"]));

      const radio = await screen.findByRole("radio", { name: external });
      expect(screen.getAllByRole("radio")).toEqual([radio]);
      expect(radio).toBeChecked();
      expect(screen.getByLabelText("Type")).not.toHaveAttribute("data-disabled");

      await chooseOption("Type", "Cash");
      fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Petty cash" } });
      await chooseOption("Currency", "NZD");
      expect(screen.getByRole("button", { name: "Create account" })).toBeEnabled();
      fireEvent.click(screen.getByRole("button", { name: "Create account" }));

      expect(await screen.findByText("account detail")).toBeInTheDocument();
      const request = await postCall(fetchMock);
      expect(JSON.parse(await request.clone().text())).toEqual({
        customerId,
        name: "Petty cash",
        type: "Cash",
        custodyMode: "External",
        currency: "NZD",
      });
    });

    it("offers Custodial alone, already selected, with Type fixed to Brokerage", async () => {
      const { fetchMock } = renderCreate(user(), undefined, tenant(["Custodial"]));

      const radio = await screen.findByRole("radio", { name: custodial });
      expect(screen.getAllByRole("radio")).toEqual([radio]);
      expect(radio).toBeChecked();
      const type = screen.getByLabelText("Type");
      expect(type).toHaveTextContent("Brokerage");
      expect(type).toHaveAttribute("data-disabled");

      fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Managed portfolio" } });
      await chooseOption("Currency", "USD");
      fireEvent.click(screen.getByRole("button", { name: "Create account" }));

      expect(await screen.findByText("account detail")).toBeInTheDocument();
      const request = await postCall(fetchMock);
      expect(JSON.parse(await request.clone().text())).toEqual({
        customerId,
        name: "Managed portfolio",
        type: "Brokerage",
        custodyMode: "Custodial",
        currency: "USD",
      });
    });

    it("shows no custody option and cannot be submitted until the tenant has loaded", async () => {
      const { fetchMock } = renderCreate(user(), undefined, null);

      expect(await screen.findByRole("radiogroup", { name: "Custody" })).toBeInTheDocument();
      expect(screen.queryAllByRole("radio")).toEqual([]);
      fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Everyday spending" } });
      await chooseOption("Currency", "NZD");
      expect(screen.getByRole("button", { name: "Create account" })).toBeDisabled();
      fireEvent.click(screen.getByRole("button", { name: "Create account" }));
      expect(await postCall(fetchMock)).toBeUndefined();
    });

    it("shows a refused custody mode at the Custody choice", async () => {
      renderCreate(
        user(),
        new Response(
          JSON.stringify({ errors: { CustodyMode: ["The tenant does not allow External accounts."] } }),
          { status: 400, headers: { "Content-Type": "application/json" } },
        ),
      );

      await fillAndSubmit();

      const custody = screen.getByRole("group", { name: "Custody" });
      expect(await within(custody).findByText("The tenant does not allow External accounts.")).toBeInTheDocument();
      expect(screen.getAllByText("The tenant does not allow External accounts.")).toHaveLength(1);
      expect(screen.queryByText("account detail")).not.toBeInTheDocument();
    });
  });

  // client-money-accounts D33: a Custodial account is offered only the currencies with a client money account.
  describe("client money currencies", () => {
    /** The list is open before the currencies are read. */
    async function expectCurrencyOptions(expected: string[]) {
      await openSelect("Currency");
      await waitFor(() => {
        const options = screen.getAllByRole("option").map((option) => option.textContent?.trim());
        expect(options.filter((option) => option !== "Select a currency")).toEqual(expected);
      });
      fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    }

    it("offers only the firm's client money currencies while Custodial is chosen", async () => {
      renderCreate(user(), undefined, tenant(["External", "Custodial"], ["USD"]));

      fireEvent.click(await screen.findByRole("radio", { name: custodial }));

      await expectCurrencyOptions(["USD"]);
    });

    it("keeps every enabled currency for an External account", async () => {
      renderCreate(user(), undefined, tenant(["External", "Custodial"], ["USD"]));

      fireEvent.click(await screen.findByRole("radio", { name: external }));
      await screen.findByLabelText("Currency");

      await expectCurrencyOptions(["NZD", "USD"]);
    });

    it("explains and blocks a Custodial account when the firm has no client money account", async () => {
      const { fetchMock } = renderCreate(user(), undefined, tenant(["External", "Custodial"], []));

      fireEvent.click(await screen.findByRole("radio", { name: custodial }));
      fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Managed portfolio" } });

      expect(
        screen.getByText("Your firm has no client money account, so a Custodial account cannot be opened."),
      ).toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Create account" })).toBeDisabled();
      fireEvent.click(screen.getByRole("button", { name: "Create account" }));
      expect(await postCall(fetchMock)).toBeUndefined();

      fireEvent.click(screen.getByRole("radio", { name: external }));
      expect(
        screen.queryByText("Your firm has no client money account, so a Custodial account cannot be opened."),
      ).not.toBeInTheDocument();
    });

    it("shows a refused currency at the currency picker", async () => {
      const message = "The tenant has no active client money account in USD, so a Custodial account cannot be opened in USD.";
      renderCreate(
        user(),
        new Response(JSON.stringify({ errors: { Currency: [message] } }), {
          status: 400,
          headers: { "Content-Type": "application/json" },
        }),
        tenant(["External", "Custodial"], ["USD"]),
      );

      fireEvent.click(await screen.findByRole("radio", { name: custodial }));
      fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Managed portfolio" } });
      await chooseOption("Currency", "USD");
      fireEvent.click(screen.getByRole("button", { name: "Create account" }));

      const picker = screen.getByLabelText("Currency").closest('[data-field="currency"]') as HTMLElement;
      expect(picker).not.toBeNull();
      expect(await within(picker).findByText(message)).toBeInTheDocument();
      expect(screen.getAllByText(message)).toHaveLength(1);
      expect(screen.queryByText("account detail")).not.toBeInTheDocument();
    });
  });
});

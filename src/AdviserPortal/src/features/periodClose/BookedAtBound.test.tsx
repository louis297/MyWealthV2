import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CreateFxConversionPage } from "@/features/transactions/CreateFxConversionPage";
import { CreateInternalTransferPage } from "@/features/transactions/CreateInternalTransferPage";
import { CreateTransactionPage } from "@/features/transactions/CreateTransactionPage";
import { adviser, json, problem, renderFees, requestsTo, stubBrowser, tenantId, type Handler } from "@/test/fees";

/** adviser-portal-period-close CL10, CL11, CL15: "Booked at" on the three entry forms of an External account. */

const tenantPath = "/tenants/by-code/north-advisory";
const nedId = "c1111111-1111-1111-1111-111111111111";
const sourceId = "a0000000-0000-0000-0000-000000000001";
const savingsId = "a0000000-0000-0000-0000-000000000002";
const usdId = "a0000000-0000-0000-0000-000000000003";
const hint = "Closed through 2026-03-31 UTC. Use 2026-04-01 13:00 or later.";
const refusal = "Booked at must be 2026-04-01 13:00 or later. The period is closed through 2026-03-31 UTC.";

function account(id: string, name: string, overrides: Record<string, unknown> = {}) {
  return {
    id,
    tenantId,
    customerId: nedId,
    name,
    type: "Bank",
    custodyMode: "External",
    currency: "NZD",
    status: "Open",
    isActive: true,
    cashBalance: 1000,
    rowVersion: "AAAA",
    ...overrides,
  };
}

function tenant(closedThrough: string | null) {
  return {
    id: tenantId,
    name: "North Advisory",
    code: "north-advisory",
    reportingCurrency: "NZD",
    allowedCustodyModes: ["External", "Custodial"],
    clientMoneyCurrencies: [],
    isActive: true,
    rowVersion: "AAAA",
    created: "2026-09-14T00:00:00+00:00",
    closedThrough,
  };
}

type Form = {
  name: string;
  path: string;
  post: string;
  /** Waits for the form and fills every input but "Booked at". */
  fill: () => Promise<void>;
  /** Review (where the form has it) and send. */
  submit: () => Promise<void>;
};

const forms: Form[] = [
  {
    name: "the transaction form",
    path: `/accounts/${sourceId}/transactions/new?type=TransferIn`,
    post: "/transactions/transfer-in",
    fill: async () => {
      fireEvent.change(await screen.findByLabelText("Amount (NZD)"), { target: { value: "100" } });
    },
    submit: async () => {
      fireEvent.click(screen.getByRole("button", { name: "Post transaction" }));
    },
  },
  {
    name: "the transfer form",
    path: `/accounts/${sourceId}/transfer`,
    post: "/transactions/transfer",
    fill: async () => {
      fireEvent.click(await screen.findByRole("radio", { name: /Ned savings/ }));
      fireEvent.change(screen.getByLabelText("Amount"), { target: { value: "100" } });
    },
    submit: async () => {
      fireEvent.click(screen.getByRole("button", { name: "Review transfer" }));
      const confirm = screen.queryByRole("button", { name: "Confirm transfer" });
      if (confirm) {
        fireEvent.click(confirm);
      }
    },
  },
  {
    name: "the convert form",
    path: `/accounts/${sourceId}/convert`,
    post: "/transactions/fx",
    fill: async () => {
      fireEvent.click(await screen.findByRole("radio", { name: /Ned USD/ }));
      fireEvent.change(screen.getByLabelText("Sell (NZD)"), { target: { value: "845.74" } });
      fireEvent.change(screen.getByLabelText("Buy (USD)"), { target: { value: "500" } });
    },
    submit: async () => {
      fireEvent.click(screen.getByRole("button", { name: "Review conversion" }));
      const confirm = screen.queryByRole("button", { name: "Confirm conversion" });
      if (confirm) {
        fireEvent.click(confirm);
      }
    },
  },
];

function server(
  closedThrough: string | null,
  options: { custodyMode?: "External" | "Custodial"; answerPost?: () => Response } = {},
): Handler {
  const custodyMode = options.custodyMode ?? "External";
  const accounts = [
    account(sourceId, "Ned bank", { custodyMode }),
    account(savingsId, "Ned savings", { custodyMode }),
    account(usdId, "Ned USD", { currency: "USD", custodyMode }),
  ];
  return (request) => {
    const url = new URL(request.url);
    const path = url.pathname.replace(/^\/api/, "");
    if (request.method === "POST") {
      return options.answerPost?.() ?? json({ id: "dddddddd-dddd-dddd-dddd-dddddddddddd" }, 201);
    }
    if (path === tenantPath) {
      return json(tenant(closedThrough));
    }
    if (path === `/accounts/${sourceId}`) {
      return json(accounts[0]);
    }
    if (path === "/accounts") {
      return json({ items: accounts, page: 1, pageSize: 100, totalCount: accounts.length });
    }
    if (path === `/users/customers/${nedId}`) {
      return json({ id: nedId, tenantId, name: "Ned North", status: "Active", rowVersion: "AAAA" });
    }
    if (path === `/accounts/${sourceId}/holdings`) {
      return json({ items: [] });
    }
    if (path === "/instruments") {
      return json({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    }
    return undefined;
  };
}

function renderForm(form: Form, handler: Handler) {
  return renderFees(
    adviser(),
    [
      { path: "/accounts/:id/transactions/new", element: <CreateTransactionPage /> },
      { path: "/accounts/:id/transfer", element: <CreateInternalTransferPage /> },
      { path: "/accounts/:id/convert", element: <CreateFxConversionPage /> },
      { path: "/accounts/:id", element: <p>account detail</p> },
    ],
    form.path,
    handler,
  );
}

function typeBookedAt(value: string) {
  fireEvent.change(screen.getByLabelText("Booked at"), { target: { value } });
}

describe.each(forms)("Booked at on $name", (form) => {
  beforeEach(() => {
    stubBrowser(form.path.split("?")[0]);
    vi.spyOn(crypto, "randomUUID").mockReturnValue("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
  });

  it("shows the hint and starts at the first open instant in local time (CL10, CL15)", async () => {
    const { requests } = renderForm(form, server("2026-03-31"));
    await form.fill();

    const input = screen.getByLabelText("Booked at");
    await waitFor(() => expect(input).toHaveAttribute("min", "2026-04-01T13:00"));
    expect(input).toHaveAccessibleDescription(expect.stringContaining(hint));
    expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(1);
  });

  it("is as before with no close date (CL10)", async () => {
    const { requests } = renderForm(form, server(null));
    await form.fill();
    await waitFor(() => expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(1));

    expect(screen.getByLabelText("Booked at")).not.toHaveAttribute("min");
    expect(screen.queryByText(/Closed through/)).not.toBeInTheDocument();
  });

  it("refuses 12:59 at the input without a request and sends 13:00 as 00:00 UTC (CL11)", async () => {
    const { requests } = renderForm(form, server("2026-03-31"));
    await form.fill();
    await waitFor(() => expect(screen.getByLabelText("Booked at")).toHaveAttribute("min", "2026-04-01T13:00"));

    typeBookedAt("2026-04-01T12:59");
    await form.submit();
    expect(screen.getByLabelText("Booked at")).toHaveAccessibleDescription(expect.stringContaining(refusal));
    expect(requests.filter((request) => request.method === "POST")).toHaveLength(0);

    typeBookedAt("2026-04-01T13:00");
    await form.submit();
    await waitFor(() => expect(requestsTo(requests, "POST", form.post)).toHaveLength(1));
    const body = (await requestsTo(requests, "POST", form.post)[0].json()) as { bookedAt: string };
    expect(new Date(body.bookedAt).toISOString()).toBe("2026-04-01T00:00:00.000Z");
  });

  it("shows a 400 with errors.BookedAt under the input and reads the Tenant item again (CL11)", async () => {
    const message = "The period is closed through 2026-04-30 (UTC). bookedAt must be 2026-05-01T00:00:00Z or later.";
    const { requests } = renderForm(
      form,
      server("2026-03-31", { answerPost: () => problem(400, { errors: { BookedAt: [message] } }) }),
    );
    await form.fill();
    await waitFor(() => expect(screen.getByLabelText("Booked at")).toHaveAttribute("min", "2026-04-01T13:00"));
    typeBookedAt("2026-04-02T09:00");

    await form.submit();

    await waitFor(() =>
      expect(screen.getByLabelText("Booked at")).toHaveAccessibleDescription(expect.stringContaining(message)),
    );
    await waitFor(() => expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(2));
  });
});

describe("Booked at on a Custodial account (CL10)", () => {
  beforeEach(() => {
    stubBrowser(`/accounts/${sourceId}/transfer`);
  });

  it.each(forms.slice(1))("has no input and no hint on $name", async (form) => {
    renderForm(form, server("2026-03-31", { custodyMode: "Custodial" }));

    expect(await screen.findByText("Booked when posted.")).toBeInTheDocument();
    expect(screen.queryByLabelText("Booked at")).not.toBeInTheDocument();
    expect(screen.queryByText(/Closed through/)).not.toBeInTheDocument();
  });
});

import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import type { Transaction } from "@/features/transactions/transactionsApi";
import {
  adviserMe,
  checksEvidence,
  completedFirstPayment,
  customerId,
  electronicVerification,
  electronicVerificationId,
  identityCheck,
  renderDueDiligence,
  world,
  type World,
} from "@/test/dueDiligence";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const formPath = `${tabPath}/verifications/${electronicVerificationId}/link`;
const dd = `/users/customers/${customerId}/due-diligence`;
const completePath = `${dd}/verifications/${electronicVerificationId}/link/complete`;

const firstDepositId = "7a000000-0000-0000-0000-000000000011";

function deposit(id: string, overrides: Partial<Transaction> = {}): Transaction {
  return {
    id,
    tenantId: "22222222-2222-2222-2222-222222222222",
    type: "TransferIn",
    cash: [
      {
        accountId: "acc00000-0000-0000-0000-000000000001",
        accountName: "Jordan Lee NZD",
        customerId,
        customerName: "Jordan Lee",
        role: "Principal",
        amount: 5000,
        currency: "NZD",
        fee: null,
      },
    ],
    bookedAt: "2026-12-21T02:00:00Z",
    rowVersion: "AAAA",
    security: [],
    bankReceipt: { valueDate: "2026-12-21", reference: "JL-1", payerName: "LEE J M", payerAccount: "****7788" },
    ...overrides,
  } as Transaction;
}

/** A deposit from a bank statement line, a hand entry with no receipt, and a deposit that was reversed. */
const deposits = [
  deposit(firstDepositId),
  deposit("7a000000-0000-0000-0000-000000000012", { bankReceipt: null }),
  deposit("7a000000-0000-0000-0000-000000000013", {
    reversedByTransactionId: "7a000000-0000-0000-0000-000000000014",
    bankReceipt: { valueDate: "2026-12-19", reference: null, payerName: "SOMEONE ELSE", payerAccount: "****0001" },
  }),
];

const openWorld = (overrides: Partial<World> = {}) =>
  world({ evidence: checksEvidence([identityCheck()], { verifications: [electronicVerification()] }), ...overrides });

function renderForm(w: World = openWorld(), handler: (request: Request) => Response | undefined = () => undefined, list = deposits) {
  stubBrowser(formPath);
  return renderDueDiligence(adviserMe(), formPath, w, (request) => {
    const url = new URL(request.url);
    if (request.method === "GET" && url.pathname === "/api/transactions") {
      return json({ items: list, page: 1, pageSize: 20, totalCount: list.length });
    }
    return handler(request);
  });
}

describe("the form of a link (adviser-portal-due-diligence-identity-checks IC12)", () => {
  it("asks for the day and lists the deposits of the Customer from a bank statement line that are not reversed", async () => {
    const { requests } = renderForm();

    expect(await screen.findByLabelText("Done on")).toHaveValue("");
    await screen.findByLabelText("2026-12-21, 5,000.00 NZD, Jordan Lee NZD, LEE J M, ****7788");
    const list = screen.getByRole("group", { name: "Deposit" });
    const radios = within(list).getAllByRole("radio");
    expect(radios.map((radio) => (radio as HTMLInputElement).labels?.[0]?.textContent)).toEqual([
      "2026-12-21, 5,000.00 NZD, Jordan Lee NZD, LEE J M, ****7788",
      "No deposit: I say how I know in the note",
    ]);
    expect(radios.some((radio) => (radio as HTMLInputElement).checked)).toBe(false);
    const read = requestsTo(requests, "GET", "/transactions")[0];
    const params = new URL(read.url).searchParams;
    expect(params.get("customerId")).toBe(customerId);
    expect(params.get("type")).toBe("TransferIn");
  });

  it("fills the day from the deposit chosen, and sends the day, the note and the receipt", async () => {
    const { requests, router } = renderForm(openWorld(), (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    );

    fireEvent.click(await screen.findByLabelText("2026-12-21, 5,000.00 NZD, Jordan Lee NZD, LEE J M, ****7788"));
    expect(screen.getByLabelText("Done on")).toHaveValue("2026-12-21");
    expect(screen.getByText("You are stating that this link was made on 2026-12-21.")).toBeInTheDocument();
    expect(screen.getByText("A completion cannot be changed. If it is wrong, withdraw the verification and record another.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", completePath)).toHaveLength(1));
    expect(await requestsTo(requests, "POST", completePath)[0].json()).toEqual({ completedOn: "2026-12-21", note: null, receipt: firstDepositId });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("marks the note required for a first payment with no deposit, and sends receipt null", async () => {
    const { requests } = renderForm(openWorld(), (request) => (request.method === "POST" ? new Response(null, { status: 204 }) : undefined));

    expect(await screen.findByLabelText("Note (required)")).toBeInTheDocument();
    fireEvent.click(screen.getByLabelText("No deposit: I say how I know in the note"));
    fireEvent.change(screen.getByLabelText("Done on"), { target: { value: "2026-12-20" } });
    fireEvent.change(screen.getByLabelText("Note (required)"), { target: { value: "The bank confirmed the account by letter." } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", completePath)).toHaveLength(1));
    expect(await requestsTo(requests, "POST", completePath)[0].json()).toEqual({
      completedOn: "2026-12-20",
      note: "The bank confirmed the account by letter.",
      receipt: null,
    });
  });

  it("asks for the day only for another mechanism, and reads no deposit", async () => {
    const biometric = electronicVerification({ link: { mechanism: "Biometric", note: null, open: true, completed: null } });
    const { requests } = renderForm(openWorld({ evidence: checksEvidence([identityCheck()], { verifications: [biometric] }) }));

    expect(await screen.findByLabelText("Done on")).toBeInTheDocument();
    expect(screen.getByText("A comparison of the face with the document")).toBeInTheDocument();
    expect(screen.queryByRole("group", { name: "Deposit" })).not.toBeInTheDocument();
    expect(screen.getByLabelText("Note")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", "/transactions")).toHaveLength(0);
  });

  it("shows the sentence and no form for a verification with no open link", async () => {
    renderForm(openWorld({ evidence: checksEvidence([identityCheck()], { verifications: [electronicVerification({ link: completedFirstPayment })] }) }));

    expect(await screen.findByText("This verification has no open link.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });

  it("shows a 400 at its field", async () => {
    renderForm(openWorld(), (request) =>
      request.method === "POST"
        ? problem(400, {
            title: "Bad Request",
            errors: { Link: ["Give the day of the link."], Receipt: ["Choose a deposit of this customer."], Note: ["Say how you know."] },
          })
        : undefined,
    );
    fireEvent.click(await screen.findByRole("button", { name: "Save" }));

    expect(await screen.findByText("Give the day of the link.")).toBeInTheDocument();
    expect(within(screen.getByRole("group", { name: "Deposit" })).getByText("Choose a deposit of this customer.")).toBeInTheDocument();
    expect(screen.getByText("Say how you know.")).toBeInTheDocument();
  });

  it("says so when there is no deposit from a bank statement line yet", async () => {
    renderForm(openWorld(), () => undefined, [deposits[1]]);

    expect(await screen.findByText("No deposit from a bank statement line yet.")).toBeInTheDocument();
    expect(screen.getByLabelText("Note (required)")).toBeInTheDocument();
  });
});

describe("the form of a link compares nothing (adviser-portal-due-diligence-identity-checks IC13)", () => {
  it("shows the name on the record and the question beside the list, and what the platform shows of a payer", async () => {
    renderForm();

    expect(await screen.findByText("The record names Jordan Mere Lee. Is this payer account in that person's name?")).toBeInTheDocument();
    expect(
      screen.getByText(
        "The platform shows the last four characters of the payer account and the name the paying bank sent. It cannot tell at which bank the account is. The platform keeps a copy of these as they are today.",
      ),
    ).toBeInTheDocument();
    const list = screen.getByRole("group", { name: "Deposit" });
    expect(list.querySelector("[data-tone]")).toBeNull();
    expect(within(list).queryByText(/match/i)).not.toBeInTheDocument();
  });
});

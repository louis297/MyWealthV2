import { screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { CreateAccountPage } from "@/features/accounts/CreateAccountPage";
import { accountPageRoute } from "@/test/accountPage";
import { admin, customer, customerId, renderPortal, tenant } from "@/test/dueDiligence";
import { json, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const newPath = `/customers/${customerId}/accounts/new`;
const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const notApproved = "A Custodial account can be opened once this customer's due diligence record is approved.";
const restrictedSentence = "A Custodial account cannot be opened while this customer is restricted.";

const state = (status: string, change: string | null = null) => ({ status, change, since: "2026-12-16T01:00:00Z" });

function customerAnswer(item: unknown) {
  return (request: Request) =>
    new URL(request.url).pathname === `/api/users/customers/${customerId}` ? json(item) : undefined;
}

function renderNew(item: unknown, firm = tenant) {
  stubBrowser(newPath);
  return renderPortal(admin(), [{ path: "/customers/:id/accounts/new", element: <CreateAccountPage /> }], newPath, customerAnswer(item), firm);
}

const closedCustodial = {
  id: accountId,
  tenantId: tenant.id,
  customerId,
  customerName: "Jordan Lee",
  name: "Growth",
  type: "Brokerage",
  custodyMode: "Custodial",
  currency: "NZD",
  status: "Closed",
  isActive: false,
  cashBalance: 0,
  rowVersion: "AAAA",
};

function renderAccount(account: unknown, item: unknown) {
  const path = `/accounts/${accountId}`;
  stubBrowser(path);
  const answer = customerAnswer(item);
  return renderPortal(admin(), [accountPageRoute], path, (request) =>
    new URL(request.url).pathname === `/api/accounts/${accountId}` ? json(account) : answer(request),
  );
}

describe("the gate before a form is sent (adviser-portal-due-diligence DD25)", () => {
  beforeEach(() => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
  });

  describe("the New account form", () => {
    it("shows Custodial and does not let it be chosen while the record is not approved, with a link to the tab", async () => {
      renderNew({ ...customer, dueDiligence: state("Submitted") });

      const custodial = await screen.findByLabelText("Custodial — held on the platform");
      await waitFor(() => expect(custodial).toBeDisabled());
      expect(screen.getByLabelText("External — held elsewhere")).not.toBeDisabled();
      const sentence = screen.getByText(notApproved);
      expect(within(sentence.parentElement!).getByRole("link", { name: "Due diligence" })).toHaveAttribute(
        "href",
        `/customers/${customerId}/due-diligence`,
      );
    });

    it("says the restriction first when the Customer is restricted", async () => {
      renderNew({ ...customer, dueDiligence: state("InPreparation"), restricted: true });

      expect(await screen.findByText(restrictedSentence)).toBeInTheDocument();
      expect(screen.queryByText(notApproved)).not.toBeInTheDocument();
      expect(screen.getByLabelText("Custodial — held on the platform")).toBeDisabled();
    });

    it("lets Custodial be chosen for an approved record with a declined change", async () => {
      renderNew({ ...customer, dueDiligence: state("Approved", "Declined") });

      const custodial = await screen.findByLabelText("Custodial — held on the platform");
      await waitFor(() => expect(screen.getByLabelText("External — held elsewhere")).toBeInTheDocument());
      expect(custodial).not.toBeDisabled();
      expect(screen.queryByText(notApproved)).not.toBeInTheDocument();
      expect(screen.queryByText(restrictedSentence)).not.toBeInTheDocument();
    });

    it("cannot be sent when Custodial is the firm's only custody mode and the record is not approved", async () => {
      renderNew({ ...customer, dueDiligence: state("None") }, { ...tenant, allowedCustodyModes: ["Custodial"] });

      expect(await screen.findByText(notApproved)).toBeInTheDocument();
      expect(screen.getByLabelText("Custodial — held on the platform")).toBeDisabled();
      expect(screen.getByLabelText("Custodial — held on the platform")).not.toBeChecked();
      expect(screen.getByRole("button", { name: "Create account" })).toBeDisabled();
    });
  });

  describe("the page of a Closed Custodial account", () => {
    it("shows the sentence in place of Reopen while the Customer's record is not approved", async () => {
      renderAccount(closedCustodial, { ...customer, dueDiligence: state("Declined") });

      expect(await screen.findByText(notApproved)).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Reopen" })).not.toBeInTheDocument();
    });

    it("offers Reopen for an approved Customer who is not restricted", async () => {
      renderAccount(closedCustodial, { ...customer, dueDiligence: state("Approved") });

      expect(await screen.findByRole("button", { name: "Reopen" })).toBeInTheDocument();
      expect(screen.queryByText(notApproved)).not.toBeInTheDocument();
    });

    it("says the restriction in place of Reopen", async () => {
      renderAccount(closedCustodial, { ...customer, dueDiligence: state("Approved"), restricted: true });

      expect(await screen.findByText(restrictedSentence)).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Reopen" })).not.toBeInTheDocument();
    });

    it("offers Reopen of a Closed External account whatever the record, and reads the Customer for it (adviser-portal-due-diligence-file DF5)", async () => {
      const { requests } = renderAccount({ ...closedCustodial, custodyMode: "External" }, { ...customer, dueDiligence: state("None") });

      expect(await screen.findByRole("button", { name: "Reopen" })).toBeInTheDocument();
      // An end of the relationship refuses a reopen of both custody modes, so the page reads the Customer item for
      // every Closed account (adviser-portal-due-diligence-file, "Found while writing").
      expect(requestsTo(requests, "GET", `/users/customers/${customerId}`).length).toBeGreaterThan(0);
    });
  });
});

describe("no account while an end of the relationship is in force (adviser-portal-due-diligence-file DF5)", () => {
  const endSentence = "An account can be opened once the end of the business relationship is withdrawn.";
  const approved = { ...customer, dueDiligence: state("Approved") };
  const ended = { ...approved, relationship: { endedOn: "2027-08-14", keepUntil: "2032-08-14" } };

  it("disables Create account for both custody modes, with the sentence and a link to the section for a TenantAdmin", async () => {
    renderNew(ended);

    expect(await screen.findByText(endSentence)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "End of the business relationship" })).toHaveAttribute(
      "href",
      `/customers/${customerId}/due-diligence#relationship-end`,
    );
    for (const mode of [/External/, /Custodial/]) {
      const radio = screen.getByRole("radio", { name: mode });
      if (!(radio as HTMLInputElement).disabled) {
        radio.click();
      }
      expect(screen.getByRole("button", { name: "Create account" })).toBeDisabled();
    }
  });

  it("says the end before the sentences of the gate of due diligence", async () => {
    renderNew({ ...ended, dueDiligence: state("InPreparation") });

    expect(await screen.findByText(endSentence)).toBeInTheDocument();
    expect(screen.queryByText(notApproved)).not.toBeInTheDocument();
  });

  it("replaces Reopen of a Closed account of either custody mode with the sentence", async () => {
    for (const custodyMode of ["Custodial", "External"]) {
      const { unmount, requests } = renderAccount({ ...closedCustodial, custodyMode, type: custodyMode === "External" ? "KiwiSaver" : "Brokerage" }, ended);
      expect(await screen.findByText(endSentence)).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Reopen" })).not.toBeInTheDocument();
      expect(requestsTo(requests, "GET", `/users/customers/${customerId}`).length).toBeGreaterThan(0);
      unmount();
    }
  });

  it("offers Reopen of a Closed External account of a Customer whose relationship has not ended", async () => {
    renderAccount({ ...closedCustodial, custodyMode: "External", type: "KiwiSaver" }, { ...approved, relationship: null });
    expect(await screen.findByRole("button", { name: "Reopen" })).toBeInTheDocument();
  });
});

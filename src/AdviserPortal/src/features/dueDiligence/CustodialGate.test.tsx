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

    it("reads the Customer for a Closed Custodial account only", async () => {
      const { requests } = renderAccount({ ...closedCustodial, custodyMode: "External" }, { ...customer, dueDiligence: state("None") });

      expect(await screen.findByRole("button", { name: "Reopen" })).toBeInTheDocument();
      expect(requestsTo(requests, "GET", `/users/customers/${customerId}`)).toHaveLength(0);
    });
  });
});

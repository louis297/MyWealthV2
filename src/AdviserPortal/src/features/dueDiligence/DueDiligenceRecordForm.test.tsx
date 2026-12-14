import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  approved,
  customerId,
  declined,
  noEvidence,
  noRecord,
  partyId,
  renderDueDiligence,
  submitted,
  world,
  type World,
} from "@/test/dueDiligence";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { problem, requestsTo, stubBrowser } from "@/test/fees";

vi.mock("@/features/session/session", async (importOriginal) => {
  const actual = await importOriginal<typeof import("@/features/session/session")>();
  return { ...actual, startLogin: vi.fn() };
});

const tabPath = `/customers/${customerId}/due-diligence`;
const formPath = `${tabPath}/edit`;
const dd = `/users/customers/${customerId}/due-diligence`;

function renderForm(w: World = world(), answer: () => Response = () => new Response(null, { status: 204 })) {
  return renderDueDiligence(admin(), formPath, w, (request) =>
    request.method === "PUT" && new URL(request.url).pathname === `/api${dd}` ? answer() : undefined,
  );
}

async function sentBody(requests: Request[]) {
  await waitFor(() => expect(requestsTo(requests, "PUT", dd)).toHaveLength(1));
  return JSON.parse(await requestsTo(requests, "PUT", dd)[0].clone().text());
}

describe("the form of the record (adviser-portal-due-diligence DD13, DD14)", () => {
  beforeEach(() => {
    stubBrowser(formPath);
  });

  it("opens with the read under the header, and sends the whole document with the id of the party and the row version", async () => {
    const { requests, router } = renderForm();

    expect(await screen.findByLabelText("First name")).toHaveValue("Jordan");
    expect(screen.getByRole("heading", { level: 1, name: "Jordan Lee" })).toBeInTheDocument();
    expect(screen.getByText("Individual")).toBeInTheDocument();
    expect(screen.getByLabelText("Middle names")).toHaveValue("Mere");
    expect(screen.getByLabelText("Family name")).toHaveValue("Lee");
    expect(screen.getByLabelText("Date of birth")).toHaveValue("1984-03-17");
    expect(screen.getByLabelText("Address line 1")).toHaveValue("12 Kelburn Parade");
    expect(screen.getByLabelText("Address line 4")).toHaveValue("");
    await waitFor(() => expect(screen.getByLabelText("Country")).toHaveTextContent("New Zealand"));
    expect(screen.getByLabelText("Purpose of the relationship")).toHaveValue("Savings for retirement in a managed portfolio.");
    expect(screen.getByLabelText("Expected deposits in a year")).toHaveValue("60000");
    for (const input of screen.getAllByRole("textbox")) {
      expect(input).not.toBeRequired();
    }

    fireEvent.change(screen.getByLabelText("Middle names"), { target: { value: "" } });
    fireEvent.change(screen.getByLabelText("Source of funds"), { target: { value: "  " } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await sentBody(requests)).toEqual({
      holderKind: "Individual",
      parties: [
        {
          id: partyId,
          role: "Customer",
          person: {
            firstName: "Jordan",
            middleNames: null,
            familyName: "Lee",
            dateOfBirth: "1984-03-17",
            address: { lines: ["12 Kelburn Parade", "Kelburn", "Wellington 6012"], country: "NZ" },
          },
        },
      ],
      relationship: {
        purpose: "Savings for retirement in a managed portfolio.",
        sourceOfFunds: null,
        expectedDeposits: { amount: 60000, currency: "NZD" },
        expectedActivity: "Monthly deposits and a rebalance each quarter.",
      },
      rowVersion: "AAAAAAAAB9E=",
    });
    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
  });

  it("starts empty for a Customer with no record, and sends no party id, a null address and a null row version", async () => {
    const { requests } = renderForm(world({ record: noRecord, evidence: noEvidence }));

    expect(await screen.findByLabelText("First name")).toHaveValue("");
    expect(screen.getByText("You can save a part and add the rest later.")).toBeInTheDocument();
    expect(screen.getByText("As the identity document shows it. A person with one name has it in Family name.")).toBeInTheDocument();
    expect(
      screen.queryByText("Changing the name or the date of birth means it has to be verified again."),
    ).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Family name"), { target: { value: "Lee" } });
    fireEvent.change(screen.getByLabelText("Expected deposits in a year"), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.parties).toEqual([
      {
        role: "Customer",
        person: { firstName: null, middleNames: null, familyName: "Lee", dateOfBirth: null, address: null },
      },
    ]);
    expect(body.relationship).toEqual({ purpose: null, sourceOfFunds: null, expectedDeposits: null, expectedActivity: null });
    expect(body.rowVersion).toBeNull();
  });

  it("says that a change of a verified name or date of birth has to be verified again", async () => {
    renderForm();

    expect(
      await screen.findByText("Changing the name or the date of birth means it has to be verified again."),
    ).toBeInTheDocument();
  });

  it("lists the countries by name and sends the code; lists the enabled currencies (DD14)", async () => {
    const { requests } = renderForm(world({ record: noRecord, evidence: noEvidence }));

    await screen.findByLabelText("First name");
    await openSelect("Country");
    // "None" first, so that a country chosen can be cleared: an address with no line and no country is null.
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["None", "Australia", "New Zealand"]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    await chooseOption("Country", "Australia");
    fireEvent.change(screen.getByLabelText("Address line 1"), { target: { value: "1 George Street" } });
    await openSelect("Currency");
    expect(screen.getAllByRole("option").map((option) => option.textContent)).toEqual(["JPY", "NZD", "USD"]);
    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    await chooseOption("Currency", "USD");
    fireEvent.change(screen.getByLabelText("Expected deposits in a year"), { target: { value: "1500.5" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const body = await sentBody(requests);
    expect(body.parties[0].person.address).toEqual({ lines: ["1 George Street"], country: "AU" });
    expect(body.relationship.expectedDeposits).toEqual({ amount: 1500.5, currency: "USD" });
  });

  it("shows each 400 at its field and errors.Status over the form with a link to the tab", async () => {
    renderForm(world(), () =>
      problem(400, {
        title: "Bad Request",
        errors: { FamilyName: ["The family name is at most 100 characters."], Status: ["The record is submitted."] },
      }),
    );

    await screen.findByLabelText("First name");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("The family name is at most 100 characters.")).toBeInTheDocument();
    expect(screen.getByText("The record is submitted.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to Due diligence" })).toHaveAttribute("href", tabPath);
  });

  it("shows the conflict notice on a 409 and keeps what was typed", async () => {
    renderForm(world(), () => problem(409, { title: "Conflict", code: "stale_row_version" }));

    await screen.findByLabelText("First name");
    fireEvent.change(screen.getByLabelText("First name"), { target: { value: "Jordy" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("This row changed. Reload and try again.")).toBeInTheDocument();
    expect(screen.getByLabelText("First name")).toHaveValue("Jordy");
  });

  it("returns to the tab on Cancel and sends nothing", async () => {
    const { requests, router } = renderForm();

    await screen.findByLabelText("First name");
    fireEvent.click(screen.getByRole("link", { name: "Cancel" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(tabPath));
    expect(requestsTo(requests, "PUT", dd)).toHaveLength(0);
  });

  it.each([
    ["submitted", submitted(), "The record is submitted. Return it to preparation to change it."],
    ["approved", approved(), "The record is approved. Start a change on the Due diligence tab."],
    ["declined", declined(), "The record is declined. Start a change on the Due diligence tab."],
  ])("shows the sentence of a record that is %s and no form", async (_state, current, sentence) => {
    renderForm(world({ record: current }));

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Back to Due diligence" })).toHaveAttribute("href", tabPath);
    expect(screen.queryByLabelText("First name")).not.toBeInTheDocument();
  });
});

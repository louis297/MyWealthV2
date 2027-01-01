import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import {
  attributedReads, filesCall, fundTaxYear, madeFile, openTaxYear, quarter, quarterCall, quarterId, renderTax, returnCall, returnFigures, T, taxYearCall, taxYearHoldersCall,
} from "@/test/fundTax";
import { F, fundName, page, requestsOf } from "@/test/managedFunds";

const yearPath = `${T}/years/2028`;
const quarterPath = `${T}/quarters/${quarterId}`;
const makeCall = `POST ${filesCall}`;
const buttons = { certificates: "Make the certificates file", reconciliation: "Make the annual reconciliation file", periodic: "Make the periodic return file" };
const bytes = "IR854,049091850,035901981\r\n";
const csv = () => new Response(bytes, { headers: { "Content-Type": "text/csv; charset=us-ascii" } });
const world = (answers: Record<string, unknown> = {}) => ({
  ...attributedReads, [taxYearCall]: fundTaxYear(), [taxYearHoldersCall]: page([]), [filesCall]: page([madeFile()]), [quarterCall]: quarter(),
  [`${quarterCall}/lines`]: page([]), [returnCall]: returnFigures(), [makeCall]: csv, ...answers,
});
const renderYear = (answers: Record<string, unknown> = {}, me = feeUser()) => renderTax(yearPath, world(answers), me);
const made = () => screen.findByRole("table", { name: "Inland Revenue files" });
const open = async (name: string) => {
  fireEvent.click(await screen.findByRole("button", { name }));
  return screen.findByRole("dialog");
};
const press = (dialog: HTMLElement) => fireEvent.click(within(dialog).getByRole("button", { name: "Make and save" }));

let blobs: Blob[];
let revoked: string[];
let saved: { href: string; download: string }[];

beforeEach(() => {
  [blobs, revoked, saved] = [[], [], []];
  vi.stubGlobal("URL", Object.assign(URL, {
    createObjectURL: vi.fn((blob: Blob) => `blob:file-${blobs.push(blob)}`),
    revokeObjectURL: vi.fn((url: string) => void revoked.push(url)),
  }));
  vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
    saved.push({ href: this.getAttribute("href") ?? "", download: this.download });
  });
});
afterEach(() => void vi.restoreAllMocks());

describe("The two files of a tax year (adviser-portal-fund-tax-statements TS10)", () => {
  it("can be made by a TenantAdmin of a year that is final, has a certificate and a fund with an IRD number", async () => {
    renderYear();

    await made();
    expect(screen.getByRole("button", { name: buttons.certificates })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: buttons.reconciliation })).toBeInTheDocument();
  });

  const [noNumber, notFinal, noCertificate] = [
    "Set the IRD number of the fund first. Overview", "The files of a tax year can be made when the year is final.", "No unit holder has a certificate for this tax year.",
  ];
  it.each([
    ["with no IRD number of the fund", fundTaxYear({ fundIrdNumber: null }), noNumber],
    ["with none, and not final", openTaxYear({ fundIrdNumber: null, certificateCount: 0 }), noNumber],
    ["that is not final", openTaxYear({ certificateCount: 0 }), notFinal],
    ["with no certificate", fundTaxYear({ certificateCount: 0 }), noCertificate],
  ])("cannot be made of a year %s, which says why once", async (_case, year, words) => {
    renderYear({ [taxYearCall]: year });

    await made();
    expect(screen.queryByRole("button", { name: /^Make the/ })).not.toBeInTheDocument();
    const shown = [noNumber, notFinal, noCertificate].flatMap((sentence) =>
      screen.queryAllByText((_text, element) => element?.tagName === "P" && element.textContent === sentence));
    expect(shown.map((sentence) => sentence.textContent)).toEqual([words]);
    expect(within(shown[0]).queryAllByRole("link").map((link) => link.getAttribute("href"))).toEqual(words === noNumber ? [T] : []);
  });

  it("say to a TenantAdmin where the statements and the report are asked for", async () => {
    renderYear();

    await made();
    const words = screen.getByText(
      /^The Fund Tax Statement of every unit holder of a tax year is made by one batch, and the Fund Tax Return Report prints these figures for the firm's records\. Both are asked for on the/,
    );
    expect(words).toHaveTextContent(/Both are asked for on the Reports page\.$/);
    expect(within(words).getByRole("link", { name: "Reports page" })).toHaveAttribute("href", "/reports");
  });

  it.each([["that is final", fundTaxYear()], ["with no IRD number of the fund", fundTaxYear({ fundIrdNumber: null })]])(
    "are made by no ComplianceOfficer of a year %s, who reads those made", async (_case, year) => {
      renderYear({ [taxYearCall]: year }, officer());

      await made();
      expect(screen.queryByRole("button", { name: /^Make/ })).not.toBeInTheDocument();
      expect(screen.queryByText(/^Set the IRD number of the fund first\./)).not.toBeInTheDocument();
      expect(screen.queryByRole("link", { name: "Reports page" })).not.toBeInTheDocument();
    });
});

describe("The dialog of a file (adviser-portal-fund-tax-statements TS11)", () => {
  const always = [
    "The file is made from the figures of this page, in the layout of Inland Revenue's file upload specification for a PIE, version 1.4 of February 2026.",
    "The platform files nothing with Inland Revenue. A person of the firm takes the file to myIR.",
    "That you made this file is recorded, with its hash and the time. The record does not say that it was filed.",
  ];
  const ofCertificates = [
    "5 certificates. 2 of them have no IRD number stored and are written with 000000000.",
    "This file holds the IRD number of every unit holder in full. Keep it as the firm keeps tax records.",
  ];

  it.each([
    [buttons.certificates, yearPath, "Certificates file (layout IR854)", "2028-03-31", ofCertificates],
    [buttons.reconciliation, yearPath, "Annual reconciliation file (layout IR853)", "2028-03-31", []],
    [buttons.periodic, quarterPath, "Periodic return file (layout IR852)", "2027-12-31", []],
  ])("of %s says what the file is, and has no field", async (button, path, title, periodEnd, more) => {
    const { requests } = renderTax(path, world());

    const dialog = await open(button);
    expect(within(dialog).getByRole("heading", { name: title })).toBeInTheDocument();
    for (const words of [`Fund: ${fundName}`, "IRD number of the fund: 049091850", `Period end: ${periodEnd}`, ...always, ...more]) {
      expect(within(dialog).getByText(words)).toBeInTheDocument();
    }
    for (const words of ofCertificates.filter((sentence) => !more.includes(sentence))) {
      expect(within(dialog).queryByText(words)).not.toBeInTheDocument();
    }
    expect(dialog.querySelectorAll("input, select, textarea, [role=combobox]")).toHaveLength(0);
    expect(requestsOf(requests, "POST", filesCall)).toEqual([]);
  });
});

describe("Make and save (adviser-portal-fund-tax-statements TS12, TS13)", () => {
  it.each([
    [buttons.certificates, yearPath, { kind: "InvestorCertificates", taxYear: 2028 }, "IR854-EXBF-20280331.csv"],
    [buttons.reconciliation, yearPath, { kind: "AnnualReconciliation", taxYear: 2028 }, "IR853-EXBF-20280331.csv"],
    [buttons.periodic, quarterPath, { kind: "PeriodicReturn", fundTaxQuarterId: quarterId }, "IR852-EXBF-20271231.csv"],
  ])("of %s sends its body once and saves the bytes under the name", async (button, path, body, name) => {
    const { requests, store } = renderTax(path, world());

    const dialog = await open(button);
    press(dialog);
    press(dialog);
    expect(await within(dialog).findByText("The file was made and saved. It is in the list of the files made.")).toBeInTheDocument();
    const sent = requestsOf(requests, "POST", filesCall);
    expect(await Promise.all(sent.map((request) => request.clone().json()))).toEqual([body]);
    expect(saved).toEqual([{ href: "blob:file-1", download: name }]);
    expect(await blobs[0].text()).toBe(bytes);
    expect(revoked).toEqual(["blob:file-1"]);
    // What was saved is nowhere in the portal.
    expect(JSON.stringify(store.getState())).not.toContain("035901981");
    expect(document.body).not.toHaveTextContent("035901981");
    expect(within(dialog).queryByRole("button", { name: "Make and save" })).not.toBeInTheDocument();
  });

  it("has the button off while the file is made", async () => {
    let answer: (response: Response) => void = () => undefined;
    renderYear({ [makeCall]: () => new Promise<Response>((resolve) => { answer = resolve; }) });

    const dialog = await open(buttons.certificates);
    press(dialog);
    await waitFor(() => expect(within(dialog).getByRole("button", { name: "Make and save" })).toBeDisabled());
    fireEvent.keyDown(dialog, { key: "Escape" });
    expect(screen.getByRole("dialog")).toBeInTheDocument();
    answer(csv());
    expect(await within(dialog).findByText(/^The file was made and saved\./)).toBeInTheDocument();
  });

  it("reads the list of the files again, and not the year", async () => {
    let files = [madeFile()];
    const { requests } = renderYear({ [filesCall]: () => json({ items: files, page: 1, pageSize: 20, totalCount: files.length }) });

    await made();
    files = [madeFile({ id: "ir-9", madeBy: { id: "u-2", name: "Robin Admin" } }), ...files];
    press(await open(buttons.certificates));
    // The list is behind the dialog, which is still open.
    expect((await screen.findByText("Robin Admin")).closest("table")).toHaveAccessibleName("Inland Revenue files");
    expect(requestsOf(requests, "GET", filesCall)).toHaveLength(2);
    expect(requestsOf(requests, "GET", taxYearCall)).toHaveLength(1);
  });
});

describe("A file that was not made (adviser-portal-fund-tax-statements TS14)", () => {
  it.each([
    ["", "Set the IRD number of the fund first."],
    ["", "This quarter is not applied."],
    ["", "The tax of this fund for tax year 2028 is not applied through 31 March 2028 yet."],
    ["", "No unit holder has a certificate for tax year 2028."],
    ["Kind", "Kind is not a kind of file."],
    ["FundTaxQuarterId", "FundTaxQuarterId is required."],
    ["TaxYear", "TaxYear is required."],
  ])("says why as the server does, under %s: %s", async (key, message) => {
    const { requests } = renderYear({ [makeCall]: () => problem(400, { errors: { [key]: [message] } }) });

    const dialog = await open(buttons.certificates);
    press(dialog);
    expect(await within(dialog).findByText(message)).toBeInTheDocument();
    expect(saved).toEqual([]);
    await waitFor(() => expect(requestsOf(requests, "GET", taxYearCall)).toHaveLength(2));
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it("keeps the message in view when the page, read again, can make no file any more", async () => {
    let refused = false;
    renderYear({
      [taxYearCall]: () => json(fundTaxYear({ fundIrdNumber: refused ? null : "049091850" })),
      [makeCall]: () => {
        refused = true;
        return problem(400, { errors: { "": ["Set the IRD number of the fund first."] } });
      },
    });

    const dialog = await open(buttons.certificates);
    press(dialog);
    await waitFor(() => expect(screen.queryByRole("button", { name: buttons.certificates, hidden: true })).not.toBeInTheDocument());
    expect(within(screen.getByRole("dialog")).getByText("Set the IRD number of the fund first.")).toBeInTheDocument();
  });

  it.each([
    [404, "The quarter was not found."], [403, "Only an administrator of the firm makes a file."], [500, "The file could not be made."],
  ])("says so for a %s", async (status, words) => {
    renderYear({ [makeCall]: () => problem(status, {}) });

    const dialog = await open(buttons.certificates);
    press(dialog);
    expect(await within(dialog).findByText(words)).toBeInTheDocument();
    expect(saved).toEqual([]);
  });

  it("says so for a call with no answer, and can be tried again", async () => {
    let calls = 0;
    renderYear({
      [makeCall]: () => {
        calls += 1;
        if (calls === 1) {
          throw new TypeError("Failed to fetch");
        }
        return csv();
      },
    });

    const dialog = await open(buttons.certificates);
    press(dialog);
    expect(await within(dialog).findByText("The file could not be made.")).toBeInTheDocument();
    press(dialog);
    expect(await within(dialog).findByText(/^The file was made and saved\./)).toBeInTheDocument();
    expect(within(dialog).queryByText("The file could not be made.")).not.toBeInTheDocument();
  });
});

import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import type { AdviceRecord } from "@/features/advice/adviceRecordsApi";
import type { Tenant } from "@/shared/types/tenant";
import { admin, advicePath, disclosuresPath, officer, sentBody } from "@/test/advice";
import {
  givenRecord,
  lackingRecord,
  openId,
  openRecord,
  recordRoute,
  recordsPath,
  recordWorld,
  renderRecords,
  withdrawnRecord,
} from "@/test/adviceRecords";
import { chooseOption } from "@/test/chooseOption";
import { tenant } from "@/test/dueDiligence";
import { type Handler, problem, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-disclosure "Disclosure on an advice record" (DS26 to DS28), with both values of the setting of the firm.

const off: Tenant = { ...tenant, disclosure: { adviceNeedsDisclosure: false } };
const on: Tenant = { ...tenant, disclosure: { adviceNeedsDisclosure: true } };
const page = `${advicePath}/disclosure`;
const givePath = `${recordsPath}/${openId}/give`;
const gap = "The disclosure of the first stage is not all given now";
const aboutTheDay =
  "You can give this record if the customer was given all of the first stage on or before the day of the advice. The platform looks at that day, and not at today.";
const nothingMissing = "Nothing is missing. You can give this record.";

const incomplete = { natureAndScope: "Incomplete" };

/** A record in preparation that lacks the disclosure and nothing else, as the server says it while the setting is on. */
const lacksDisclosure = (overrides: Partial<AdviceRecord> = {}) =>
  openRecord({ disclosure: incomplete, missing: ["Disclosure"], ...overrides });

function open(record: AdviceRecord, firm: Tenant = on, handler?: Handler, me = admin()) {
  return renderRecords(me, recordRoute(record.id), recordWorld([record]), handler, firm);
}

const restsOn = async () => within((await screen.findByRole("heading", { name: "What it rests on" })).parentElement as HTMLElement);
const stillNeeded = async () =>
  within((await screen.findByRole("heading", { name: "Before this record can be given" })).parentElement as HTMLElement);
const give = () => screen.getByRole("button", { name: "Give" });
const dialog = () => within(screen.getByRole("dialog"));

describe("the line Disclosure on the page of a record (adviser-portal-disclosure DS26)", () => {
  beforeEach(() => stubBrowser(recordRoute(openId)));

  it.each([
    ["Complete", "Disclosure of the first stage: all given."],
    ["Incomplete", "Disclosure of the first stage: not all given."],
  ])("says how it is now for a record in preparation that reads %s", async (natureAndScope, words) => {
    const { requests } = open(openRecord({ disclosure: { natureAndScope } }), off);

    const part = await restsOn();
    expect(part.getByText(words, { exact: false })).toBeInTheDocument();
    expect(part.getByText("As it is now. The give looks at the day of the advice.", { exact: false })).toBeInTheDocument();
    expect(part.getByRole("link", { name: "Disclosure" })).toHaveAttribute("href", page);
    expect(part.queryByText(/Your firm gives advice only after it/)).not.toBeInTheDocument();
    // The page reads it of the item: it sends no read of the disclosure of the Customer.
    expect(requestsTo(requests, "GET", disclosuresPath)).toEqual([]);
  });

  it("says that the firm gives advice only after it while the setting is on, and draws it in no tone", async () => {
    open(lacksDisclosure());

    const part = await restsOn();
    expect(part.getByText("Your firm gives advice only after it.", { exact: false })).toBeInTheDocument();
    const line = part.getByText("Disclosure of the first stage: not all given.", { exact: false });
    expect(line.closest("[data-tone]")).toBeNull();
  });

  it.each([
    [{ natureAndScope: "Complete" }, "On the day of the advice the disclosure of the first stage was all given."],
    [incomplete, "On the day of the advice the disclosure of the first stage was not all given."],
    [null, "Whether the disclosure was given was not kept: this record was given before the platform kept it."],
  ])("says of a given record what the give kept (%o)", async (disclosure, words) => {
    open(givenRecord({ disclosure }));

    const part = await restsOn();
    expect(part.getByText(words, { exact: false })).toBeInTheDocument();
    expect(part.getByRole("link", { name: "Disclosure" })).toHaveAttribute("href", page);
    expect(part.queryByText(/As it is now/)).not.toBeInTheDocument();
    expect(part.queryByText(/Your firm gives advice only after it/)).not.toBeInTheDocument();
  });

  it("says it of a withdrawn record too", async () => {
    open({ ...withdrawnRecord(), disclosure: incomplete });

    expect(await screen.findByText(/was not all given\./)).toBeInTheDocument();
  });
});

describe("Disclosure in what a record still needs (adviser-portal-disclosure DS27)", () => {
  beforeEach(() => stubBrowser(recordRoute(openId)));

  it("names it last, as a link to the page of the disclosure, and leaves Give disabled while anything else is missing", async () => {
    const lacking = lackingRecord();
    open({ ...lacking, disclosure: incomplete, missing: ["Disclosure", ...lacking.missing] });

    const list = await stillNeeded();
    const items = list.getAllByRole("listitem");
    expect(items.length).toBe(lacking.missing.length + lacking.recommendations[0].missing.length + 1);
    expect(items.at(-1)).toHaveTextContent(gap);
    expect(within(items.at(-1) as HTMLElement).getByRole("link", { name: gap })).toHaveAttribute("href", page);
    expect(give()).toBeDisabled();
    expect(screen.getByText("See what is still missing above.")).toBeInTheDocument();
    expect(screen.queryByText(aboutTheDay)).not.toBeInTheDocument();
  });

  it("enables Give when it is the only name, and says which day the platform looks at", async () => {
    open(lacksDisclosure());

    const list = await stillNeeded();
    expect(list.getAllByRole("listitem").map((item) => item.textContent)).toEqual([gap]);
    expect(list.getByText(aboutTheDay)).toBeInTheDocument();
    expect(list.queryByText(nothingMissing)).not.toBeInTheDocument();
    expect(give()).toBeEnabled();
    expect(screen.queryByText("See what is still missing above.")).not.toBeInTheDocument();
  });

  it("leaves Give disabled when a recommendation lacks something beside it", async () => {
    const [recommendation] = lackingRecord().recommendations;
    open(lacksDisclosure({ recommendations: [recommendation] }));

    await stillNeeded();
    expect(give()).toBeDisabled();
    expect(screen.queryByText(aboutTheDay)).not.toBeInTheDocument();
  });

  it("says that nothing is missing with no name at all", async () => {
    open(openRecord({ disclosure: incomplete }), off);

    const list = await stillNeeded();
    expect(list.getByText(nothingMissing)).toBeInTheDocument();
    expect(list.queryByText(aboutTheDay)).not.toBeInTheDocument();
    expect(give()).toBeEnabled();
  });
});

describe("the give and the disclosure (adviser-portal-disclosure DS28)", () => {
  beforeEach(() => stubBrowser(recordRoute(openId)));
  const settingOn = "Your firm gives advice only after its disclosure. The platform looks at the disclosure as it was on the day you enter.";
  const settingOff =
    "The disclosure of the first stage is not all given now. Your firm does not ask for it before a give. The record keeps whether it was all given on the day you enter.";

  async function openDialog(record: AdviceRecord, firm: Tenant, handler?: Handler) {
    const view = open(record, firm, handler);
    await stillNeeded();
    fireEvent.click(give());
    expect(dialog().getByText(/After this nobody can change the record/)).toBeInTheDocument();
    return view;
  }

  it("says what the setting asks for while it is on, with all given now too", async () => {
    await openDialog(openRecord(), on);

    expect(dialog().getByText(settingOn)).toBeInTheDocument();
    expect(dialog().queryByText(settingOff)).not.toBeInTheDocument();
  });

  it("says while the setting is off that not all is given now, and that the record keeps it", async () => {
    await openDialog(openRecord({ disclosure: incomplete }), off);

    expect(dialog().getByText(settingOff)).toBeInTheDocument();
    expect(dialog().queryByText(settingOn)).not.toBeInTheDocument();
  });

  it("says neither while the setting is off and all is given", async () => {
    await openDialog(openRecord(), off);

    expect(dialog().queryByText(settingOn)).not.toBeInTheDocument();
    expect(dialog().queryByText(settingOff)).not.toBeInTheDocument();
  });

  it("shows the refusal of the gate with a link, keeps what was typed and reads the record again", async () => {
    const detail =
      "This firm gives advice only after its disclosure. The customer has not been given these sections, or they have changed since: Fees.";
    const { requests, router } = await openDialog(lacksDisclosure(), on, (request) =>
      request.method === "POST"
        ? problem(400, { code: "disclosure_required", title: "Disclosure is required", detail })
        : undefined,
    );

    fireEvent.change(dialog().getByLabelText("Given to the customer on"), { target: { value: "2027-03-11" } });
    await chooseOption("How", "Email", dialog());
    fireEvent.click(dialog().getByRole("button", { name: "Give" }));

    expect(await dialog().findByText(detail)).toBeInTheDocument();
    expect(dialog().getByText("Disclosure is required")).toBeInTheDocument();
    expect(dialog().getByRole("link", { name: "Disclosure" })).toHaveAttribute("href", page);
    expect(dialog().getByLabelText("Given to the customer on")).toHaveValue("2027-03-11");
    expect(dialog().getByLabelText("How")).toHaveTextContent("Email");
    expect(router.state.location.pathname).toBe(recordRoute(openId));
    await waitFor(() => expect(requestsTo(requests, "GET", `${recordsPath}/${openId}`)).toHaveLength(2));
    expect(await sentBody(requests, "POST", givePath)).toMatchObject({ givenOn: "2027-03-11", channel: "Email" });
  });

  it("shows no link for another refusal", async () => {
    await openDialog(lacksDisclosure(), on, (request) =>
      request.method === "POST" ? problem(400, { errors: { GivenOn: ["GivenOn is after tomorrow."] } }) : undefined,
    );

    fireEvent.click(dialog().getByRole("button", { name: "Give" }));

    expect(await dialog().findByText("GivenOn is after tomorrow.")).toBeInTheDocument();
    expect(dialog().queryByRole("link")).not.toBeInTheDocument();
  });
});

describe("the disclosure of a record for a ComplianceOfficer (adviser-portal-disclosure DS30)", () => {
  beforeEach(() => stubBrowser(recordRoute(openId)));

  it("shows the line and the entry of the list, with no action", async () => {
    open(lacksDisclosure(), on, undefined, officer());

    expect((await stillNeeded()).getByRole("link", { name: gap })).toBeInTheDocument();
    expect((await restsOn()).getByRole("link", { name: "Disclosure" })).toHaveAttribute("href", page);
    expect(screen.queryByRole("button", { name: "Give" })).not.toBeInTheDocument();
  });
});

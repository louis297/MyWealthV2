import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { today } from "@/features/advice/adviceParts";
import type { CustomerDisclosures } from "@/features/disclosure/disclosureApi";
import { formatInstant } from "@/shared/time/instant";
import { admin, advicePath, adviser, disclosuresPath, nothingDisclosed, officer, sentBody } from "@/test/advice";
import { chooseOption, openSelect } from "@/test/chooseOption";
import {
  adviserStatementPath,
  alexId,
  allGiven,
  type DisclosureWorld,
  disclosureWorld,
  event,
  feesChanged,
  firstWrittenAt,
  newFees,
  noStatement,
  nothingGiven,
  renderDisclosure,
  secondLineId,
  secondWrittenAt,
  statement,
  statementPath,
  texts,
  thirdWrittenAt,
} from "@/test/disclosure";
import { type Handler, json, problem, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-disclosure "The form of a disclosure line" (DS18 to DS22).

const pagePath = `${advicePath}/disclosure`;
const formPath = `${pagePath}/new`;
const writtenQuestion = "Was it given in writing?";
const offeredQuestion = "Was the customer told that it is available in writing on request?";
const aboutAlex = "The statement about Alex Adviser";
const versionField = "Version of your firm's statement";

const box = (name: string) => screen.getByRole("checkbox", { name });
const record = () => screen.getByRole("button", { name: "Record" });

function answer(question: string, name: "Yes" | "No") {
  return within(screen.getByRole("group", { name: question })).getByRole("radio", { name });
}

/** The part of the form of one thing to tick, with what a person can open under it. */
function part(name: string) {
  return within(box(name).closest("[data-tick]") as HTMLElement);
}

/** What a read of the Customer says when the firm changed the statement about Alex after it was given. */
function adviserChanged(): CustomerDisclosures {
  return feesChanged({ adviser: { ...allGiven().adviser, version: 2, changedIn: 2, reliability: event, state: "Changed" } });
}

function open(world: Partial<DisclosureWorld> = {}, handler?: Handler, me = admin()) {
  return renderDisclosure(me, formPath, disclosureWorld(world), handler);
}

const answerPost =
  (response: () => Response | Promise<Response>): Handler =>
  (request) =>
    request.method === "POST" ? response() : undefined;
const created = () => json({ id: secondLineId }, 201);

const posts = (requests: Request[]) => requestsTo(requests, "POST", disclosuresPath);

/** Answers everything but what was given. */
async function fillHow() {
  await screen.findByRole("heading", { name: "Record a disclosure" });
  await chooseOption("How", "Email");
  fireEvent.click(answer(writtenQuestion, "Yes"));
}

describe("the form of a disclosure line to start with (adviser-portal-disclosure DS18)", () => {
  beforeEach(() => stubBrowser(formPath));

  it("starts with today, and with nothing chosen, answered or ticked", async () => {
    open(undefined);

    expect(await screen.findByRole("heading", { name: "Record a disclosure" })).toBeInTheDocument();
    expect(screen.getByLabelText("Given to the customer on")).toHaveValue(today());
    expect(screen.getByLabelText("How")).toHaveTextContent("");
    expect(answer(writtenQuestion, "Yes")).not.toBeChecked();
    expect(answer(writtenQuestion, "No")).not.toBeChecked();
    expect(screen.getByLabelText(versionField)).toHaveTextContent(`Version 3, written ${formatInstant(thirdWrittenAt)}`);
    // Wide enough for the version and the minute it was written (adviser-portal-control-widths).
    expect(screen.getByLabelText(versionField).closest("[data-slot=field]")).toHaveAttribute("data-width", "long");
    expect(screen.getAllByRole("checkbox")).toHaveLength(7);
    for (const tick of screen.getAllByRole("checkbox")) {
      expect(tick).not.toBeChecked();
    }
    expect(screen.getByLabelText("Note")).toHaveValue("");
    expect(screen.getByLabelText("Note")).toHaveAttribute("maxlength", "1000");
    for (const sentence of [
      "Record what the customer was really given, on the day they were given it. The platform sends nothing: recording a line gives the customer nothing.",
      "On paper, in an email or as a file.",
      "The platform refuses nothing because of either answer. It keeps what you state.",
      "Choose the version the customer was given.",
      "For example that a change was explained in words. The customer does not read this note.",
      "A line cannot be changed after it is recorded: a wrong one is withdrawn and recorded again. The customer reads the line in their portal, with the texts of the version you name.",
    ]) {
      expect(screen.getByText(sentence)).toBeInTheDocument();
    }
  });

  it("asks whether the customer was told of the writing only when it was not given in writing", async () => {
    open();

    await screen.findByRole("heading", { name: "Record a disclosure" });
    expect(screen.queryByRole("group", { name: offeredQuestion })).not.toBeInTheDocument();
    fireEvent.click(answer(writtenQuestion, "Yes"));
    expect(screen.queryByRole("group", { name: offeredQuestion })).not.toBeInTheDocument();
    fireEvent.click(answer(writtenQuestion, "No"));
    expect(answer(offeredQuestion, "Yes")).not.toBeChecked();
    expect(answer(offeredQuestion, "No")).not.toBeChecked();
  });

  it("shows no choice of a version while there is one only", async () => {
    open({ statement: statement(1), disclosures: allGiven() });

    await screen.findByRole("heading", { name: "Record a disclosure" });
    expect(screen.queryByLabelText(versionField)).not.toBeInTheDocument();
  });
});

describe("the sections the form offers (adviser-portal-disclosure DS19)", () => {
  beforeEach(() => stubBrowser(formPath));

  it("offers each section with a text under the heading of its stage, with the state of the Customer", async () => {
    open();

    const first = within(await screen.findByRole("group", { name: "When the nature and scope of the advice is known" }));
    expect(first.getAllByRole("checkbox").map((tick) => (tick as HTMLInputElement).labels?.[0].textContent)).toEqual([
      "Products and providers",
      "Limits of the advice",
      "Fees",
      "Conflicts of interest and incentives",
    ]);
    const second = within(screen.getByRole("group", { name: "With the advice" }));
    expect(second.getAllByRole("checkbox").map((tick) => (tick as HTMLInputElement).labels?.[0].textContent)).toEqual([
      "Complaints and dispute resolution",
      "Duties",
    ]);
    expect(box("Products and providers")).toHaveAccessibleDescription("Given on 2026-12-23");
    expect(box("Fees")).toHaveAccessibleDescription("Changed since it was given");
  });

  it("says of a section that it was not given", async () => {
    open({ statement: statement(1), disclosures: nothingGiven() });

    await screen.findByRole("heading", { name: "Record a disclosure" });
    expect(box("Fees")).toHaveAccessibleDescription("Not given");
    expect(box(aboutAlex)).toHaveAccessibleDescription("Not given");
  });

  it("opens the text of a section, with the sentence about the rates under the fees only", async () => {
    open();

    await screen.findByRole("heading", { name: "Record a disclosure" });
    expect(screen.queryByText(newFees)).not.toBeInTheDocument();
    fireEvent.click(part("Fees").getByRole("button", { name: "Read the text" }));
    expect(part("Fees").getByText(newFees)).toBeInTheDocument();
    const rates = "The customer is shown the advisory fee rates of the day you enter.";
    expect(part("Fees").getByText(rates)).toBeInTheDocument();

    fireEvent.click(part("Duties").getByRole("button", { name: "Read the text" }));
    expect(part("Duties").getByText(texts.Duties)).toBeInTheDocument();
    expect(part("Duties").queryByText(rates)).not.toBeInTheDocument();
  });

  it("reads an earlier version, offers what has a text in it, shows no state and drops the tick of a section without one", async () => {
    const withReliability = statement(3, {
      sections: statement().sections.map((section) =>
        section.section === "Reliability" ? { ...section, text: "An event of the firm.", changedIn: 3 } : section,
      ),
    });
    const { requests } = open({ statement: withReliability });

    fireEvent.click(await screen.findByRole("checkbox", { name: "Reliability events of the firm" }));
    fireEvent.click(box("Limits of the advice"));
    await openSelect(versionField);
    expect((await screen.findAllByRole("option")).map((option) => option.textContent)).toEqual([
      `Version 3, written ${formatInstant(thirdWrittenAt)}`,
      `Version 2, written ${formatInstant(secondWrittenAt)}`,
      `Version 1, written ${formatInstant(firstWrittenAt)}`,
    ]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    expect(requestsTo(requests, "GET", `${statementPath}/versions/1`)).toHaveLength(0);
    await chooseOption(versionField, `Version 1, written ${formatInstant(firstWrittenAt)}`);

    await waitFor(() => expect(requestsTo(requests, "GET", `${statementPath}/versions/1`)).toHaveLength(1));
    await waitFor(() => expect(screen.queryByRole("checkbox", { name: "Reliability events of the firm" })).not.toBeInTheDocument());
    expect(await screen.findByRole("checkbox", { name: "Limits of the advice" })).toBeChecked();
    expect(box("Limits of the advice")).not.toHaveAccessibleDescription();
    fireEvent.click(part("Limits of the advice").getByRole("button", { name: "Read the text" }));
    expect(screen.getByText("We give no advice on insurrance, loans or property.")).toBeInTheDocument();

    await chooseOption(versionField, `Version 3, written ${formatInstant(thirdWrittenAt)}`);
    expect(await screen.findByRole("checkbox", { name: "Reliability events of the firm" })).not.toBeChecked();
    expect(box("Limits of the advice")).toBeChecked();
  });

  it("offers no section while the firm has no statement", async () => {
    open({ statement: noStatement, disclosures: { ...nothingDisclosed, adviser: nothingGiven().adviser } });

    expect(await screen.findByText("Your firm has no disclosure statement yet.")).toBeInTheDocument();
    expect(screen.getAllByRole("checkbox")).toEqual([box(aboutAlex)]);
  });
});

describe("the statement about the Adviser in the form (adviser-portal-disclosure DS20)", () => {
  beforeEach(() => stubBrowser(formPath));

  it("offers the statement at its current version with its state, and opens its two sentences", async () => {
    const { requests } = open({ disclosures: adviserChanged() });

    await screen.findByRole("heading", { name: "Record a disclosure" });
    expect(box(aboutAlex)).toHaveAccessibleDescription("Changed since it was given");
    expect(screen.queryByText(/A finding of the Disciplinary Committee/)).not.toBeInTheDocument();
    fireEvent.click(part(aboutAlex).getByRole("button", { name: "Read it" }));
    expect(screen.getByText("Alex Adviser is a financial adviser and gives advice on behalf of your firm.")).toBeInTheDocument();
    expect(screen.getByText(/A finding of the Disciplinary Committee/)).toBeInTheDocument();
    expect(requests.filter((request) => request.url.includes("adviser-statement"))).toEqual([]);
  });

  it.each([
    ["a TenantAdmin", admin(), adviserStatementPath, "/users/me/adviser-statement"],
    ["an Adviser", adviser(), "/users/me/adviser-statement", adviserStatementPath],
  ])("reads the versions for %s with the call of the role, and sends the one chosen", async (_who, me, path, other) => {
    const { requests } = open({ disclosures: adviserChanged() }, answerPost(created), me);

    await fillHow();
    fireEvent.click(box(aboutAlex));
    fireEvent.click(part(aboutAlex).getByRole("button", { name: "Another version" }));
    await chooseOption(`Version of the statement about Alex Adviser`, `Version 1, written ${formatInstant(firstWrittenAt)}`);
    expect(requestsTo(requests, "GET", path)).toHaveLength(1);
    expect(requestsTo(requests, "GET", other)).toHaveLength(0);
    // What the page has of the statement is of the current version, so it shows neither the state nor the sentences.
    expect(box(aboutAlex)).toHaveAccessibleDescription("Version 1");
    expect(part(aboutAlex).queryByRole("button", { name: "Read it" })).not.toBeInTheDocument();

    fireEvent.click(record());
    await waitFor(() => expect(posts(requests)).toHaveLength(1));
    expect(await sentBody(requests, "POST", disclosuresPath)).toMatchObject({ adviserId: alexId, adviserVersion: 1 });
  });

  it("offers no other version while there is one only", async () => {
    open();

    await screen.findByRole("heading", { name: "Record a disclosure" });
    expect(screen.queryByRole("button", { name: "Another version" })).not.toBeInTheDocument();
  });

  it("offers no checkbox when the firm has written none, and says who writes it", async () => {
    open({ disclosures: feesChanged({ adviser: nothingDisclosed.adviser }) }, undefined, adviser());

    expect(await screen.findByText("Your firm has written no statement about Alex Adviser.")).toBeInTheDocument();
    expect(screen.getByText("A TenantAdmin of your firm writes it.")).toBeInTheDocument();
    expect(screen.queryByRole("checkbox", { name: aboutAlex })).not.toBeInTheDocument();
  });
});

describe("Record (adviser-portal-disclosure DS21, DS22)", () => {
  beforeEach(() => stubBrowser(formPath));

  it("sends nothing while something is missing, and says what", async () => {
    const { requests } = open();

    fireEvent.change(await screen.findByLabelText("Given to the customer on"), { target: { value: "" } });
    fireEvent.click(record());

    expect(await screen.findByText("Enter the day.")).toBeInTheDocument();
    expect(screen.getByText("Choose how it was given.")).toBeInTheDocument();
    expect(screen.getByText("Tick what the customer was given.")).toBeInTheDocument();
    expect(screen.getAllByText("Answer Yes or No.")).toHaveLength(1);

    fireEvent.click(answer(writtenQuestion, "No"));
    fireEvent.click(record());
    expect(within(screen.getByRole("group", { name: offeredQuestion })).getByText("Answer Yes or No.")).toBeInTheDocument();
    expect(within(screen.getByRole("group", { name: writtenQuestion })).queryByText("Answer Yes or No.")).not.toBeInTheDocument();
    expect(posts(requests)).toHaveLength(0);
  });

  it("sends the sections with the version, in the order of the statement, and opens the page of the disclosure", async () => {
    const { requests, router } = open(undefined, answerPost(created));

    await fillHow();
    fireEvent.change(screen.getByLabelText("Given to the customer on"), { target: { value: "2027-03-12" } });
    fireEvent.click(box("Duties"));
    fireEvent.click(box("Fees"));
    fireEvent.change(screen.getByLabelText("Note"), { target: { value: " Explained the change. " } });
    fireEvent.click(record());

    await waitFor(() => expect(router.state.location.pathname).toBe(pagePath));
    expect(await sentBody(requests, "POST", disclosuresPath)).toEqual({
      givenOn: "2027-03-12",
      channel: "Email",
      inWriting: true,
      writtenOffered: null,
      statementVersion: 3,
      sections: ["Fees", "Duties"],
      adviserId: null,
      adviserVersion: null,
      note: "Explained the change.",
    });
    await waitFor(() => expect(requestsTo(requests, "GET", disclosuresPath).length).toBeGreaterThan(1));
  });

  it("sends the statement about the Adviser with no version of the firm's statement, and the second answer with No", async () => {
    const { requests } = open(undefined, answerPost(created));

    await screen.findByRole("heading", { name: "Record a disclosure" });
    await chooseOption("How", "In person");
    fireEvent.click(answer(writtenQuestion, "No"));
    fireEvent.click(answer(offeredQuestion, "No"));
    fireEvent.click(box(aboutAlex));
    fireEvent.click(record());

    await waitFor(() => expect(posts(requests)).toHaveLength(1));
    expect(await sentBody(requests, "POST", disclosuresPath)).toEqual({
      givenOn: today(),
      channel: "InPerson",
      inWriting: false,
      writtenOffered: false,
      statementVersion: null,
      sections: [],
      adviserId: alexId,
      adviserVersion: 1,
      note: null,
    });
  });

  it("forgets the second answer when the first turns to Yes", async () => {
    const { requests } = open(undefined, answerPost(created));

    await fillHow();
    fireEvent.click(answer(writtenQuestion, "No"));
    fireEvent.click(answer(offeredQuestion, "Yes"));
    fireEvent.click(answer(writtenQuestion, "Yes"));
    fireEvent.click(box("Fees"));
    fireEvent.click(record());

    await waitFor(() => expect(posts(requests)).toHaveLength(1));
    expect(await sentBody(requests, "POST", disclosuresPath)).toMatchObject({ inWriting: true, writtenOffered: null });
  });

  it("is disabled while its request is on its way", async () => {
    let release: (response: Response) => void = () => undefined;
    const { requests } = open(undefined, answerPost(() => new Promise<Response>((resolve) => (release = resolve))));

    await fillHow();
    fireEvent.click(box("Fees"));
    fireEvent.click(record());
    await waitFor(() => expect(record()).toBeDisabled());
    fireEvent.click(record());
    expect(posts(requests)).toHaveLength(1);
    release(created());
    expect(await screen.findByRole("heading", { name: "Disclosure lines" })).toBeInTheDocument();
  });

  it("shows each refusal at its field, and keeps what was typed", async () => {
    const errors = {
      GivenOn: ["GivenOn is before the day version 3 was written."],
      Channel: ["Channel is refused."],
      InWriting: ["InWriting is refused."],
      StatementVersion: ["StatementVersion is refused."],
      Sections: ["Sections is refused."],
      AdviserId: ["AdviserId is refused."],
      AdviserVersion: ["AdviserVersion is refused."],
      Note: ["Note is refused."],
    };
    const { router } = open(undefined, answerPost(() => problem(400, { errors })));

    await fillHow();
    fireEvent.click(box("Fees"));
    fireEvent.click(box(aboutAlex));
    fireEvent.change(screen.getByLabelText("Note"), { target: { value: "Typed." } });
    fireEvent.click(record());

    for (const [message] of Object.values(errors)) {
      expect(await screen.findByText(message)).toBeInTheDocument();
    }
    expect(within(screen.getByRole("group", { name: writtenQuestion })).getByText("InWriting is refused.")).toBeInTheDocument();
    expect(part(aboutAlex).getByText("AdviserId is refused.")).toBeInTheDocument();
    expect(part(aboutAlex).getByText("AdviserVersion is refused.")).toBeInTheDocument();
    expect(screen.getByLabelText("Note")).toHaveValue("Typed.");
    expect(box("Fees")).toBeChecked();
    expect(router.state.location.pathname).toBe(formPath);
  });

  it("says that a request failed", async () => {
    open(undefined, answerPost(() => new Response("", { status: 502 })));

    await fillHow();
    fireEvent.click(box("Fees"));
    fireEvent.click(record());

    expect(await screen.findByText("The request failed.")).toBeInTheDocument();
    expect(record()).toBeEnabled();
  });

  it("returns to the page of the disclosure on Cancel and sends nothing", async () => {
    const { requests, router } = open();

    fireEvent.click(await screen.findByRole("link", { name: "Cancel" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(pagePath));
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it("shows a ComplianceOfficer that the role reads, and sends no call of the form", async () => {
    const { requests } = open(undefined, undefined, officer());

    expect(await screen.findByText("Your role reads this and does not change it.")).toBeInTheDocument();
    expect(requests.filter((request) => request.url.includes("disclosure"))).toEqual([]);
  });
});

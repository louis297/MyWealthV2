import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { admin, sentBody } from "@/test/advice";
import {
  adviserStatement,
  adviserStatementPath,
  alexId,
  askingTenant,
  disclosureWorld,
  event,
  firstWrittenAt,
  noAdviserStatement,
  renderDisclosure,
  secondWrittenAt,
} from "@/test/disclosure";
import { type Handler, problem, requestsTo, stubBrowser } from "@/test/fees";

// adviser-portal-disclosure "The adviser statement" (DS6 to DS10).

const pagePath = `/advisers/${alexId}`;
const formPath = `${pagePath}/statement/new`;
const isAdviser = "Alex Adviser is a financial adviser and gives advice on behalf of your firm.";
const settingSentence =
  "Your firm gives advice only after its disclosure. No advice record can be given to a customer of Alex Adviser until a statement is written.";

async function section() {
  return within((await screen.findByRole("heading", { name: "Adviser statement" })).closest("section") as HTMLElement);
}

/** One answer of a question of the form. */
function answer(question: string, name: "Yes" | "No") {
  return within(screen.getByRole("group", { name: question })).getByRole("radio", { name });
}

const isQuestion = "Is Alex Adviser a financial adviser who gives advice on behalf of your firm?";
const materialQuestion = "Does this version change the statement materially?";
const save = () => screen.getByRole("button", { name: "Save" });
const answerPut =
  (response: () => Response): Handler =>
  (request) =>
    request.method === "PUT" ? response() : undefined;
const noContent = () => new Response(null, { status: 204 });

describe("the section Adviser statement (adviser-portal-disclosure DS6, DS7)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("shows the current version with who wrote it, its two answers and its versions", async () => {
    renderDisclosure(admin(), pagePath);

    const statement = await section();
    expect(await statement.findByText(`Version 2, written ${formatInstant(secondWrittenAt)} by Pat Admin`)).toBeInTheDocument();
    expect(statement.getByText(isAdviser)).toBeInTheDocument();
    expect(statement.getByText("Reliability events")).toBeInTheDocument();
    const events = statement.getByText(/A finding of the Disciplinary Committee/);
    expect(events.textContent).toBe(event);
    // A text of words breaks between them, and not as an id does.
    expect(events.closest(".break-all")).toBeNull();
    expect(statement.getByText("Last changed materially in version 2")).toBeInTheDocument();
    expect(statement.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      `Version 2, written ${formatInstant(secondWrittenAt)}. A material change.`,
      `Version 1, written ${formatInstant(firstWrittenAt)}. A material change.`,
    ]);
    expect(statement.getByRole("link", { name: `Version 1, written ${formatInstant(firstWrittenAt)}` })).toHaveAttribute(
      "href",
      `${pagePath}/statement/versions/1`,
    );
    expect(statement.getByRole("link", { name: "Write a new version" })).toHaveAttribute("href", formPath);
    expect(
      statement.getByText("A customer who is given this statement reads it. It says what your firm states. The platform looks nothing up."),
    ).toBeInTheDocument();
  });

  it("says that a version is not a material change", async () => {
    const lines = adviserStatement().versions.map((line) => ({ ...line, material: line.version === 1 }));
    renderDisclosure(admin(), pagePath, disclosureWorld({ adviserStatement: adviserStatement(2, { versions: lines, changedIn: 1 }) }));

    const statement = await section();
    expect((await statement.findAllByRole("listitem"))[0]).toHaveTextContent(/Not a material change\.$/);
  });

  it("shows the sentences for no event and for a person who is no financial adviser, and no list with one version", async () => {
    renderDisclosure(admin(), pagePath, disclosureWorld({ adviserStatement: adviserStatement(1, { financialAdviser: false }) }));

    const statement = await section();
    expect(
      await statement.findByText("Your firm states that Alex Adviser is not a financial adviser who gives advice on its behalf."),
    ).toBeInTheDocument();
    expect(statement.getByText("Your firm states no reliability event for Alex Adviser.")).toBeInTheDocument();
    expect(statement.queryByRole("listitem")).not.toBeInTheDocument();
    expect(statement.queryByText("Versions")).not.toBeInTheDocument();
  });

  it("shows its sentence and Write a statement when the firm has written none", async () => {
    renderDisclosure(admin(), pagePath, disclosureWorld({ adviserStatement: noAdviserStatement }));

    const statement = await section();
    expect(
      await statement.findByText("No statement written. Your firm states nothing about Alex Adviser for its disclosure."),
    ).toBeInTheDocument();
    expect(statement.getByRole("link", { name: "Write a statement" })).toHaveAttribute("href", formPath);
    expect(statement.queryByText(/^Version/)).not.toBeInTheDocument();
    expect(statement.queryByText(settingSentence)).not.toBeInTheDocument();
  });

  it("says what the firm's setting stops, only while it is on and nothing is written", async () => {
    renderDisclosure(admin(), pagePath, disclosureWorld({ adviserStatement: noAdviserStatement }), undefined, askingTenant);

    expect(await (await section()).findByText(settingSentence)).toBeInTheDocument();
  });

  it("does not say it of an Adviser who has a statement", async () => {
    renderDisclosure(admin(), pagePath, disclosureWorld(), undefined, askingTenant);

    const statement = await section();
    expect(await statement.findByText(isAdviser)).toBeInTheDocument();
    expect(statement.queryByText(settingSentence)).not.toBeInTheDocument();
  });

  it("keeps the page of the Adviser when the statement cannot be read", async () => {
    renderDisclosure(admin(), pagePath, undefined, (request) => (request.url.endsWith("/adviser-statement") ? problem(500, {}) : undefined));

    expect(await (await section()).findByText("The adviser statement could not be read.")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Alex Adviser" })).toBeInTheDocument();
  });
});

describe("the form of a new version of an adviser statement (adviser-portal-disclosure DS8, DS9)", () => {
  beforeEach(() => stubBrowser(formPath));

  it("starts with the current version, and asks about the change with neither answer chosen", async () => {
    renderDisclosure(admin(), formPath);

    expect(await screen.findByRole("heading", { name: "New version of the statement about Alex Adviser" })).toBeInTheDocument();
    expect(answer(isQuestion, "Yes")).toBeChecked();
    expect(screen.getByLabelText("Reliability events")).toHaveValue(event);
    expect(answer(materialQuestion, "Yes")).not.toBeChecked();
    expect(answer(materialQuestion, "No")).not.toBeChecked();
    expect(save()).toBeDisabled();
    for (const sentence of [
      "Each reliability event that happened to this person, with enough detail to identify it and its date. Leave it empty when your firm states none.",
      "This is information about a person. Every customer who is given this statement reads it.",
      "Yes: a customer who was given the earlier statement then reads as changed, until they are given this one. No: nothing is asked of anyone. An event that leaves the text only because its 5 years have passed is one case for No.",
      "A version is never changed or removed. A correction is another version.",
    ]) {
      expect(screen.getByText(sentence)).toBeInTheDocument();
    }
    expect(screen.queryByText("A first statement always counts as a change.")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Reliability events")).toHaveAttribute("maxlength", "2000");

    fireEvent.click(answer(materialQuestion, "No"));
    expect(save()).toBeEnabled();
  });

  it("sends the whole statement with the version it was read from, and says so on the page of the Adviser", async () => {
    const { requests, router } = renderDisclosure(admin(), formPath, undefined, answerPut(noContent));

    fireEvent.change(await screen.findByLabelText("Reliability events"), { target: { value: "  " } });
    fireEvent.click(answer(isQuestion, "No"));
    fireEvent.click(answer(materialQuestion, "Yes"));
    fireEvent.click(save());

    expect(await screen.findByText("Version 3 is now the statement about Alex Adviser.")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(pagePath);
    expect(await sentBody(requests, "PUT", adviserStatementPath)).toEqual({
      replaces: 2,
      financialAdviser: false,
      reliability: null,
      material: true,
    });
    await waitFor(() => expect(requestsTo(requests, "GET", adviserStatementPath).length).toBeGreaterThan(1));
  });

  it("asks for a first statement no question about a change, and sends that it is one", async () => {
    const { requests } = renderDisclosure(
      admin(),
      formPath,
      disclosureWorld({ adviserStatement: noAdviserStatement }),
      answerPut(noContent),
    );

    expect(await screen.findByRole("heading", { name: "First statement about Alex Adviser" })).toBeInTheDocument();
    expect(screen.queryByRole("group", { name: materialQuestion })).not.toBeInTheDocument();
    expect(screen.getByText("A first statement always counts as a change.")).toBeInTheDocument();
    expect(answer(isQuestion, "Yes")).not.toBeChecked();
    expect(answer(isQuestion, "No")).not.toBeChecked();
    expect(save()).toBeDisabled();

    fireEvent.click(answer(isQuestion, "Yes"));
    fireEvent.change(screen.getByLabelText("Reliability events"), { target: { value: " An event. " } });
    fireEvent.click(save());

    expect(await screen.findByText("Version 1 is now the statement about Alex Adviser.")).toBeInTheDocument();
    expect(await sentBody(requests, "PUT", adviserStatementPath)).toEqual({
      replaces: 0,
      financialAdviser: true,
      reliability: "An event.",
      material: true,
    });
  });

  it("shows a refusal at its field, and keeps what was typed", async () => {
    const refusal = answerPut(() =>
      problem(400, { errors: { Reliability: ["Reliability must be at most 2000 characters."], FinancialAdviser: ["FinancialAdviser is required."], Material: ["Material is required."] } }),
    );
    renderDisclosure(admin(), formPath, undefined, refusal);

    fireEvent.change(await screen.findByLabelText("Reliability events"), { target: { value: "Typed." } });
    fireEvent.click(answer(materialQuestion, "No"));
    fireEvent.click(save());

    expect(await screen.findByText("Reliability must be at most 2000 characters.")).toBeInTheDocument();
    expect(screen.getByText("FinancialAdviser is required.")).toBeInTheDocument();
    expect(screen.getByText("Material is required.")).toBeInTheDocument();
    expect(screen.getByLabelText("Reliability events")).toHaveValue("Typed.");
  });

  it("says that someone wrote a version meanwhile, with a link, and keeps what was typed", async () => {
    const { requests } = renderDisclosure(admin(), formPath, undefined, answerPut(() => problem(409, { code: "stale_row_version" })));

    fireEvent.change(await screen.findByLabelText("Reliability events"), { target: { value: "Typed." } });
    fireEvent.click(answer(materialQuestion, "No"));
    fireEvent.click(save());

    expect(
      await screen.findByText(/Someone wrote a new version while this form was open\. Open the adviser's page and make your change again\./),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Alex Adviser" })).toHaveAttribute("href", pagePath);
    expect(screen.getByLabelText("Reliability events")).toHaveValue("Typed.");
    expect(requestsTo(requests, "GET", adviserStatementPath)).toHaveLength(1);
  });

  it("returns to the page of the Adviser on Cancel and sends nothing", async () => {
    const { requests, router } = renderDisclosure(admin(), formPath);

    fireEvent.click(await screen.findByRole("link", { name: "Cancel" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(pagePath));
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });
});

describe("the page of a version of an adviser statement (adviser-portal-disclosure DS10)", () => {
  beforeEach(() => stubBrowser(pagePath));

  it("shows an earlier version with no action, and says that it is no longer the current one", async () => {
    renderDisclosure(admin(), `${pagePath}/statement/versions/1`);

    expect(await screen.findByRole("heading", { name: "Version 1 of the statement about Alex Adviser" })).toBeInTheDocument();
    expect(
      await screen.findByText("This version is no longer the current one. The disclosure lines that name it still read by it."),
    ).toBeInTheDocument();
    expect(screen.getByText(`Version 1, written ${formatInstant(firstWrittenAt)} by Pat Admin`)).toBeInTheDocument();
    expect(screen.getByText(isAdviser)).toBeInTheDocument();
    expect(screen.getByText("Your firm states no reliability event for Alex Adviser.")).toBeInTheDocument();
    expect(screen.getByText("Last changed materially in version 1")).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^Write/ })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Alex Adviser" })).toHaveAttribute("href", pagePath);
  });

  it("does not say so of the current one", async () => {
    renderDisclosure(admin(), `${pagePath}/statement/versions/2`);

    expect(await screen.findByText(`Version 2, written ${formatInstant(secondWrittenAt)} by Pat Admin`)).toBeInTheDocument();
    expect(screen.queryByText(/no longer the current one/)).not.toBeInTheDocument();
  });

  it("shows Not found for a number that is no version", async () => {
    renderDisclosure(admin(), `${pagePath}/statement/versions/7`);

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});

import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { adviceWorld, disclosure, disclosureId, laterDisclosure, renderAdvice, section } from "@/test/advice";

const path = `/advice/disclosures/${disclosureId}`;
const notWritten = "It was told to you and not given in writing. You can read it here, and you can ask your adviser for it in writing.";
const ratesSentence = "These were the rates on that day. The rates of an account today are on the page of the account.";

/** The page of a line, once it shows its heading. */
async function open(line = disclosure()) {
  renderAdvice(path, adviceWorld({ disclosures: [line] }));
  const heading = await screen.findByRole("heading", { level: 1, name: `What you were given on ${line.givenOn}` });
  return heading.closest("main") as HTMLElement;
}

const headings = (main: HTMLElement) => within(main).getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent);

describe("how it was given (customer-portal-disclosure C130)", () => {
  it("keeps the day of the heading on one line", async () => {
    const main = await open();

    expect(within(within(main).getByRole("heading", { level: 1 })).getByText("2026-12-23")).toHaveClass("whitespace-nowrap");
  });

  it("names the firm and the channel, and says in writing", async () => {
    const main = await open();

    expect(within(main).getByText("North Advice Limited gave you this by email, in writing.")).toBeInTheDocument();
    expect(within(main).queryByText(notWritten)).toBeNull();
    expect(
      within(main).getByText(
        "This is a record of what your adviser's firm gave you. The firm may have changed its information since: this page shows it as you were given it. If you were not given this, or it is not what you were told, tell your adviser or the firm.",
      ),
    ).toBeInTheDocument();
  });

  it.each([true, false])("says that it was told and can be read here, whatever writtenOffered says: %s", async (writtenOffered) => {
    const main = await open(disclosure({ channel: "InPerson", inWriting: false, writtenOffered }));

    const how = within(main).getByText("North Advice Limited gave you this in person.");
    expect([...(how.parentElement as HTMLElement).children].map((child) => child.textContent)).toEqual([how.textContent, notWritten]);
  });
});

describe("the firm's words (customer-portal-disclosure C131, C132)", () => {
  it("shows each section of the line under its heading, in the order of the statement, and the version", async () => {
    const main = await open();

    const words = await section("The firm's words");
    expect(within(words).getByText("These are the firm's own words, as they were on that day.")).toBeInTheDocument();
    expect(within(words).getAllByRole("heading", { level: 3 }).map((heading) => heading.textContent)).toEqual([
      "What we give advice on",
      "The limits of our advice",
      "Fees for advice",
      "Conflicts of interest and incentives",
    ]);
    const products = within(words).getByRole("heading", { level: 3, name: "What we give advice on" }).parentElement as HTMLElement;
    const text = within(products).getByText(/We give advice on our own model portfolios/);
    expect(text.textContent).toBe("We give advice on our own model portfolios.\n\nWe give no advice on the products of another provider.");
    expect(text).toHaveClass("whitespace-pre-line");
    expect(within(words).getByText("Version 1 of the firm's statement.")).toBeInTheDocument();
    expect(headings(main)).toEqual(["The firm's words", "Your adviser", "Your acknowledgement"]);
  });

  it("shows no such block for a line with no section", async () => {
    const main = await open(disclosure({ statement: null, advisoryFeeSchedules: undefined }));

    expect(headings(main)).toEqual(["Your adviser", "Your acknowledgement"]);
    expect(main).not.toHaveTextContent(/firm's own words|Version/);
  });

  it("shows the rates of the day under the text of the fees, one block for each currency (C132)", async () => {
    await open(
      disclosure({
        advisoryFeeSchedules: [
          { currency: "NZD", effectiveFrom: "2026-01-18", bands: [{ from: 0, ratePercent: 1 }, { from: 500000, ratePercent: 0.75 }] },
          { currency: "USD", effectiveFrom: "2026-01-18", bands: [{ from: 0, ratePercent: 1.2 }] },
        ],
      }),
    );

    const fees = screen.getByRole("heading", { level: 3, name: "Fees for advice" }).parentElement as HTMLElement;
    expect(within(fees).getByText("We charge no fee for the advice itself.")).toBeInTheDocument();
    expect(within(fees).getByText("The firm's advisory fee rates on 2026-12-23")).toBeInTheDocument();
    const rates = within(fees).getByRole("table", { name: "Advisory fee rates of accounts in NZD" });
    expect(within(rates).getAllByRole("row").map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["Part of the account's value", "Rate a year"],
      ["Up to 500,000.00 NZD", "1%"],
      ["Above 500,000.00 NZD", "0.75%"],
    ]);
    expect(within(fees).getByText("Accounts in USD")).toBeInTheDocument();
    expect(within(fees).getByText("1.2% a year of the account's value.")).toBeInTheDocument();
    expect(within(fees).getByText(ratesSentence)).toBeInTheDocument();
  });

  it.each([
    ["an empty list", disclosure({ advisoryFeeSchedules: [] })],
    ["a line that does not name the fees", laterDisclosure({ id: disclosureId })],
  ])("shows no rates for %s (C132)", async (_, line) => {
    const main = await open(line);

    expect(main).not.toHaveTextContent(/advisory fee rates|rates on that day/);
    expect(within(main).queryByRole("table")).toBeNull();
  });
});

describe("the adviser of the line (customer-portal-disclosure C133)", () => {
  it("names the adviser with the name the line kept, and says what the firm stated", async () => {
    await open();

    const adviser = await section("Your adviser");
    expect(within(adviser).getByText("Your adviser then: Alex Adviser.")).toBeInTheDocument();
    expect(within(adviser).getByText("Alex Adviser is a financial adviser and gives advice on behalf of North Advice Limited.")).toBeInTheDocument();
    expect(within(adviser).queryByText("Reliability events")).toBeNull();
  });

  it("shows the reliability events only when there is a text, and no sentence for an adviser who is no financial adviser", async () => {
    const reliability = "A finding of the Disciplinary Committee of 2026-02-03.\nSample text.";
    await open(disclosure({ adviser: { name: "Alex Adviser", version: 2, financialAdviser: false, reliability } }));

    const adviser = await section("Your adviser");
    expect(within(adviser).getByRole("heading", { level: 3, name: "Reliability events" })).toBeInTheDocument();
    expect(within(adviser).getByText(/A finding of the Disciplinary Committee/).textContent).toBe(reliability);
    expect(adviser).not.toHaveTextContent(/financial adviser|version/i);
  });

  it("shows no such block for a line that names no adviser", async () => {
    const main = await open(laterDisclosure({ id: disclosureId }));

    expect(headings(main)).toEqual(["The firm's words"]);
    expect(main).not.toHaveTextContent("Your adviser then");
  });
});

describe("the acknowledgement of the line (customer-portal-disclosure C134)", () => {
  it("says on which day and how the customer told the firm", async () => {
    await open(disclosure({ acknowledgement: { on: "2026-12-24", channel: "Phone" } }));

    expect(within(await section("Your acknowledgement")).getByText("You told the firm on 2026-12-24, by phone, that you received this.")).toBeInTheDocument();
  });

  it("shows nothing in its place when there is none", async () => {
    const main = await open(disclosure({ acknowledgement: null }));

    expect(headings(main)).toEqual(["The firm's words", "Your adviser"]);
    expect(main).not.toHaveTextContent(/received|acknowledge/i);
  });
});

describe("a line the customer cannot read (customer-portal-disclosure C135)", () => {
  it("says Not found on its address", async () => {
    const { router } = renderAdvice(path, adviceWorld({ disclosures: [] }));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(path);
    expect(screen.queryByText(/withdrawn|This is a record/)).toBeNull();
  });
});

import { fireEvent, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { adviceWorld, disclosure, disclosureId, laterDisclosure, laterDisclosureId, renderAdvice, section } from "@/test/advice";

const title = "What the firm told you about itself";
const intro =
  "What your adviser's firm gave you about itself: what it gives advice on, what it charges, how to complain. Each entry shows it as you were given it.";

describe("what the firm told the customer about itself (customer-portal-disclosure C127 to C129)", () => {
  it("says that nothing is recorded, under what the section is for (C127)", async () => {
    renderAdvice("/advice", adviceWorld({ disclosures: [] }));

    const told = await section(title);
    expect(await within(told).findByText("Nothing of this kind is recorded yet.")).toBeInTheDocument();
    expect(within(told).getByText(intro)).toBeInTheDocument();
    expect(within(told).queryByRole("listitem")).toBeNull();
    expect(within(told).queryByRole("link")).toBeNull();
  });

  it("lists the lines, the latest first, with only what each one holds (C128)", async () => {
    const spoken = laterDisclosure({
      id: "0a1b2c3d-0000-4000-8000-000000000003",
      givenOn: "2027-11-04",
      channel: "InPerson",
      inWriting: false,
      writtenOffered: true,
      statement: null,
      adviser: { name: "Blair Adviser", version: 2, financialAdviser: false, reliability: "A finding of 2026-02-03." },
    });
    renderAdvice("/advice", adviceWorld({ disclosures: [spoken, laterDisclosure(), disclosure()] }));

    const told = await section(title);
    await within(told).findByRole("link", { name: "Given to you on 2026-12-23, by email" });
    expect(within(told).getByText(intro)).toBeInTheDocument();
    expect(within(told).getAllByRole("listitem").map((item) => [...item.children].map((child) => child.textContent))).toEqual([
      ["Given to you on 2027-11-04, in person", "About your adviser, Blair Adviser"],
      ["Given to you on 2026-12-29, by email", "Complaints, Our duties"],
      [
        "Given to you on 2026-12-23, by email",
        "What we give advice on, The limits of our advice, Fees for advice, Conflicts of interest and incentives",
        "About your adviser, Alex Adviser",
        "You told the firm on 2026-12-24 that you received it.",
      ],
    ]);
    expect(within(told).getAllByRole("link").map((link) => link.getAttribute("href"))).toEqual([
      "/advice/disclosures/0a1b2c3d-0000-4000-8000-000000000003",
      `/advice/disclosures/${laterDisclosureId}`,
      `/advice/disclosures/${disclosureId}`,
    ]);
    expect(told).not.toHaveTextContent(/version|in writing|A finding/i);
  });

  it("opens the page of a line, with Advice current in the nav (C129)", async () => {
    const { router } = renderAdvice("/advice");

    fireEvent.click(await screen.findByRole("link", { name: "Given to you on 2026-12-23, by email" }));

    expect(await screen.findByRole("heading", { level: 1, name: "What you were given on 2026-12-23" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/advice/disclosures/${disclosureId}`);
    const nav = screen.getByRole("navigation", { name: "Main" });
    const current = within(nav).getAllByRole("link").filter((link) => link.hasAttribute("data-active"));
    expect(current.map((link) => link.textContent)).toEqual(["Advice"]);
  });
});

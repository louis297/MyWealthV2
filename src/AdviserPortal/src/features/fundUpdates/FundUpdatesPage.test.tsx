import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, requestsTo } from "@/test/fees";
import { renderUpdates, U, updatedFund } from "@/test/fundUpdates";
import { F, fundName, page } from "@/test/managedFunds";

const tabs = [["Quarter ends", U], ["Returns", `${U}/returns`], ["Texts", `${U}/texts`], ["Target mix", `${U}/target-mix`]];
const shown = async () => within(await screen.findByRole("navigation", { name: "Fund update pages" })).getAllByRole("link");

describe("The fund updates page of a fund (adviser-portal-fund-update UP8)", () => {
  it.each([["a TenantAdmin", feeUser()], ["a ComplianceOfficer", officer()]])("shows %s its header with no action and the four tabs, each a route", async (_who, me) => {
    const { requests } = renderUpdates(U, { [U]: page([]) }, me);

    expect((await shown()).map((link) => [link.textContent, link.getAttribute("href")])).toEqual(tabs);
    expect(screen.getByRole("heading", { level: 1, name: `Fund updates of ${fundName}` })).toBeInTheDocument();
    const header = document.querySelector("[data-slot=fund-updates-header]") as HTMLElement;
    for (const words of ["Base currency NZD", "Open", "Unit EXBF"]) {
      expect(within(header).getByText(words)).toBeInTheDocument();
    }
    expect(within(header).getByRole("link", { name: "The fund" })).toHaveAttribute("href", F);
    expect(within(header).queryByRole("button")).not.toBeInTheDocument();
    expect(screen.getAllByText("Every date on this page is a UTC date.")).toHaveLength(1);
    // The page of the fund has its own header and its seven tabs; this page stands beside it.
    expect(screen.queryByRole("navigation", { name: "Fund pages" })).not.toBeInTheDocument();
    expect(requestsTo(requests, "GET", F)).toHaveLength(1);
  });

  it.each([
    [U, "Quarter ends"],
    [`${U}/2028-03-31`, "Quarter ends"],
    [`${U}/returns`, "Returns"],
    [`${U}/texts`, "Texts"],
    [`${U}/texts/edit`, "Texts"],
    [`${U}/target-mix`, "Target mix"],
    [`${U}/target-mix/new`, "Target mix"],
    [`${U}/target-mix/m-1/edit`, "Target mix"],
  ])("keeps the header on %s and marks the tab %s", async (path, label) => {
    renderUpdates(path);

    expect((await shown()).filter((link) => link.getAttribute("aria-current") === "page").map((link) => link.textContent)).toEqual([label]);
    expect(screen.getByRole("heading", { level: 1, name: `Fund updates of ${fundName}` })).toBeInTheDocument();
  });

  it("shows a Closed fund with no unit, with the four tabs", async () => {
    renderUpdates(U, { [F]: updatedFund({ status: "Closed", isActive: false, unit: null }) });

    expect(await shown()).toHaveLength(4);
    expect(screen.getByText("Closed")).toBeInTheDocument();
    expect(screen.getByText("No unit")).toBeInTheDocument();
  });

  it("says that a fund is not found", async () => {
    renderUpdates(U, { [F]: () => new Response("", { status: 404 }) });

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.queryByRole("navigation")).not.toBeInTheDocument();
  });
});

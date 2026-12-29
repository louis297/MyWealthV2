import { render, screen, within } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { describe, expect, it } from "vitest";
import { PageTabs, type PageTab } from "@/components/portal";

// adviser-portal-page-structure PS1, PS6, PS7: the page tabs are a row of links under the header of a page, each a
// route, drawn by one shared component.

const tabs: PageTab[] = [
  { to: "/things/1", label: "Overview", end: true },
  { to: "/things/1/holdings", label: "Holdings" },
  { to: "/things/1/activity", label: "Activity" },
];

function renderAt(path: string, shown: PageTab[] = tabs) {
  const element = <PageTabs label="Thing pages" tabs={shown} />;
  const router = createMemoryRouter(
    [
      { path: "/things/1", element },
      { path: "/things/1/holdings", element },
      { path: "/things/1/holdings/:lineId", element },
      { path: "/things/1/activity", element },
      { path: "/things/1/notes/:noteId?", element },
      { path: "/things/1/notes-of-others", element },
    ],
    { initialEntries: [path] },
  );
  render(<RouterProvider router={router} />);
  return router;
}

describe("PageTabs (adviser-portal-page-structure PS1, PS6, PS7)", () => {
  it("is a navigation named by its label, with a link per tab in order", () => {
    renderAt("/things/1");
    const nav = screen.getByRole("navigation", { name: "Thing pages" });
    const links = within(nav).getAllByRole("link");
    expect(links.map((link) => link.textContent)).toEqual(["Overview", "Holdings", "Activity"]);
    expect(links.map((link) => link.getAttribute("href"))).toEqual(["/things/1", "/things/1/holdings", "/things/1/activity"]);
  });

  it.each([
    ["/things/1", "Overview"],
    ["/things/1/holdings", "Holdings"],
    ["/things/1/holdings/7", "Holdings"],
    ["/things/1/activity", "Activity"],
  ])("marks one tab current at %s: %s", (path, label) => {
    renderAt(path);
    const nav = screen.getByRole("navigation", { name: "Thing pages" });
    const current = within(nav)
      .getAllByRole("link")
      .filter((link) => link.getAttribute("aria-current") === "page");
    expect(current.map((link) => link.textContent)).toEqual([label]);
  });

  // adviser-portal-fund-pricing-errors PE1.
  it.each([
    ["/things/1/notes", ["Holdings"]],
    ["/things/1/notes/7", ["Holdings"]],
    ["/things/1/holdings", ["Holdings"]],
    ["/things/1/notes-of-others", []],
  ])("marks a tab current on the other paths it names, and under them: %s", (path, labels) => {
    renderAt(path, [tabs[0], { ...tabs[1], also: ["/things/1/notes"] }, tabs[2]]);
    const nav = screen.getByRole("navigation", { name: "Thing pages" });
    const current = within(nav).queryAllByRole("link", { current: "page" });
    expect(current.map((link) => link.textContent)).toEqual(labels);
    expect(within(nav).getAllByRole("link").filter((link) => link.className.includes("shadow-sm"))).toEqual(current);
  });

  it("draws only the tabs it is given: a tab left out is not shown, and none is disabled (PS6)", () => {
    renderAt("/things/1", [tabs[0], tabs[2]]);
    const nav = screen.getByRole("navigation", { name: "Thing pages" });
    expect(within(nav).getAllByRole("link").map((link) => link.textContent)).toEqual(["Overview", "Activity"]);
    expect(within(nav).queryByText("Holdings")).toBeNull();
    expect(nav.querySelector("[aria-disabled], [disabled]")).toBeNull();
  });

  it("is one row that scrolls sideways and does not wrap (PS7)", () => {
    renderAt("/things/1");
    const nav = screen.getByRole("navigation", { name: "Thing pages" });
    expect(nav).toHaveAttribute("data-slot", "page-tabs");
    expect(nav.className).toContain("overflow-x-auto");
    expect(nav.className).toContain("whitespace-nowrap");
    expect(nav.className).not.toContain("flex-wrap");
  });

  it("opens the tab of a link that is followed", async () => {
    const router = renderAt("/things/1");
    screen.getByRole("link", { name: "Activity" }).click();
    expect(await screen.findByRole("link", { name: "Activity", current: "page" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/things/1/activity");
  });
});

import { screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { admin, advicePath, factFindPath } from "@/test/advice";
import { recordWorld, renderRecords } from "@/test/adviceRecords";
import { sent } from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";

describe("the page of a version of a fact find (adviser-portal-advice-records AR2)", () => {
  beforeEach(() => stubBrowser(`${advicePath}/fact-find/versions/1`));

  it("shows the version with its sentence, without the net worth and without an action", async () => {
    const { requests } = renderRecords(admin(), `${advicePath}/fact-find/versions/1`);

    expect(
      await screen.findByText(
        `Version 1 of the fact find, kept on ${formatInstant("2026-12-29T03:20:00Z")} because advice or a review of advice rests on it. It does not change.`,
      ),
    ).toBeInTheDocument();
    expect(screen.getByText("Salary")).toBeInTheDocument();
    expect(screen.getByText("Retire at 65")).toBeInTheDocument();
    expect(screen.queryByText("On the platform")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Edit the fact find" })).not.toBeInTheDocument();
    expect(sent(requests)).toContain(`GET ${factFindPath}/versions/1`);
    expect(sent(requests)).not.toContain(`GET ${factFindPath}`);
  });

  it("says Not found for a number that is no version", async () => {
    renderRecords(admin(), `${advicePath}/fact-find/versions/7`, recordWorld());

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});

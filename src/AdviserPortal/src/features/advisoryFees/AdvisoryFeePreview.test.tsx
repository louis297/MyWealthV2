import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AdvisoryScheduleDetailPage } from "@/features/advisoryFees/AdvisoryScheduleDetailPage";
import { CreateAdvisorySchedulePage } from "@/features/advisoryFees/CreateAdvisorySchedulePage";
import { advisorySchedule } from "@/test/advisoryFees";
import { chooseOption } from "@/test/chooseOption";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";

const id = "a0000000-0000-0000-0000-000000000001";
const routes = [
  { path: "/fees/advisory/new", element: <CreateAdvisorySchedulePage /> },
  { path: "/fees/advisory/:id", element: <AdvisoryScheduleDetailPage /> },
];

type PreviewBody = { currency: string; bands: { from: number; ratePercent: number }[]; values: number[] };

/** The values are not the arithmetic of the bands on purpose, so the page must show them as sent. */
function previewResponse(body: PreviewBody) {
  return json({
    currency: "NZD",
    items: body.values.map((value, index) => ({
      value,
      bands: [
        { from: 0, ratePercent: body.bands[0].ratePercent, slice: Math.min(value, 500000), fee: 5000 + index },
        ...(value > 500000 ? [{ from: 500000, ratePercent: 0.75, slice: value - 500000, fee: 2250 }] : []),
      ],
      annualFee: 7250 + index,
      effectiveRatePercent: 0.9583,
      dailyAccrual: 19.8630137,
    })),
  });
}

const answerPreviews: Handler = async (request) => {
  const url = new URL(request.url);
  if (request.method === "POST" && url.pathname === "/api/fees/advisory-schedules/preview") {
    return previewResponse((await request.json()) as PreviewBody);
  }
  if (request.method === "GET" && url.pathname === `/api/fees/advisory-schedules/${id}`) {
    return json(advisorySchedule());
  }
  return undefined;
};

function type(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } });
}

function fieldOf(label: string) {
  return within(screen.getByLabelText(label).closest('[data-slot="field"]') as HTMLElement);
}

async function fillSchedule() {
  await chooseOption("Currency", "NZD");
  type("Band 1 rate (%)", "1");
  fireEvent.click(screen.getByRole("button", { name: "Add band" }));
  type("Band 2 from", "500000");
  type("Band 2 rate (%)", "0.75");
}

function previews(requests: Request[]) {
  return requestsTo(requests, "POST", "/fees/advisory-schedules/preview");
}

const settle = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

describe("advisory fee preview (adviser-portal-advisory-fees FA13)", () => {
  beforeEach(() => {
    stubBrowser("/fees/advisory/new");
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("sends nothing and says why while the form is incomplete", async () => {
    const { requests } = renderFees(feeUser(), routes, "/fees/advisory/new", answerPreviews);
    await chooseOption("Currency", "NZD");
    await settle(400);

    expect(screen.getByText("Complete the bands to see a preview.")).toBeInTheDocument();
    expect(previews(requests)).toHaveLength(0);
  });

  it("sends one preview of the currency, the bands and the prefilled values, without effectiveFrom", async () => {
    const { requests } = renderFees(feeUser(), routes, "/fees/advisory/new", answerPreviews);
    await fillSchedule();
    type("Effective from", "2027-02-08");

    await screen.findByRole("table", { name: "Fee preview" });
    await settle(400);
    const sent = previews(requests);
    expect(sent).toHaveLength(1);
    expect(await sent[0].json()).toEqual({
      currency: "NZD",
      bands: [
        { from: 0, ratePercent: 1 },
        { from: 500000, ratePercent: 0.75 },
      ],
      values: [100000, 500000, 1000000],
    });
  });

  it("shows the fee of a year, the rate and one day as sent, the bands and the sentence under it", async () => {
    renderFees(feeUser(), routes, "/fees/advisory/new", answerPreviews);
    await fillSchedule();

    const table = await screen.findByRole("table", { name: "Fee preview" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent?.trim())).toEqual([
      "Account value",
      "Fee of a year",
      "Rate",
      "One day",
      "Bands",
    ]);
    const third = within(within(table).getByText("1,000,000.00 NZD").closest("tr") as HTMLElement);
    expect(third.getByText("7,252.00 NZD")).toBeInTheDocument();
    expect(third.getByText("0.9583%")).toBeInTheDocument();
    expect(third.getByText("19.86301370")).toBeInTheDocument();
    // adviser-portal-page-pass PP4.
    expect(numericColumns(table)).toEqual(numericOnly(["Account value", "Fee of a year", "Rate", "One day"]));
    fireEvent.click(third.getByRole("button", { name: "Show bands for 1,000,000.00 NZD" }));
    expect(numericColumns(screen.getByRole("table", { name: "Bands for 1,000,000.00 NZD" }))).toEqual(
      numericOnly(["From", "Rate", "Slice", "Band fee"]),
    );
    const bands = within(screen.getByRole("table", { name: "Bands for 1,000,000.00 NZD" }));
    const second = within(bands.getByText("0.75%").closest("tr") as HTMLElement);
    // From and slice are both 500,000.00.
    expect(second.getAllByText("500,000.00 NZD")).toHaveLength(2);
    expect(second.getByText("2,250.00 NZD")).toBeInTheDocument();
    expect(
      screen.getByText("A real day is charged on the stored value of the account on that day. This is not a quote."),
    ).toBeInTheDocument();
  });

  it("does not let a late response from an older request overwrite a newer one", async () => {
    let releaseFirst: () => void = () => {};
    const firstHeld = new Promise<void>((resolve) => {
      releaseFirst = resolve;
    });
    const { requests } = renderFees(feeUser(), routes, "/fees/advisory/new", async (request) => {
      if (request.method !== "POST" || !request.url.endsWith("/preview")) {
        return undefined;
      }
      const body = (await request.json()) as PreviewBody;
      if (body.values[0] === 100000) {
        await firstHeld;
      }
      return previewResponse(body);
    });
    await fillSchedule();
    await waitFor(() => expect(previews(requests)).toHaveLength(1));

    type("Account value 1", "200000");
    const table = await screen.findByRole("table", { name: "Fee preview" });
    expect(within(table).getByText("200,000.00 NZD")).toBeInTheDocument();

    releaseFirst();
    await settle(50);
    expect(screen.queryByText("100,000.00 NZD")).not.toBeInTheDocument();
  });

  it("waits 300 ms after the last change and previews up to 5 values", async () => {
    const { requests } = renderFees(feeUser(), routes, "/fees/advisory/new", answerPreviews);
    await fillSchedule();
    await waitFor(() => expect(previews(requests)).toHaveLength(1));

    type("Account value 2", "250000");
    type("Account value 2", "260000");
    await settle(150);
    expect(previews(requests)).toHaveLength(1);
    await waitFor(() => expect(previews(requests)).toHaveLength(2));
    expect((await previews(requests)[1].json()).values).toEqual([100000, 260000, 1000000]);

    fireEvent.click(screen.getByRole("button", { name: "Add value" }));
    fireEvent.click(screen.getByRole("button", { name: "Add value" }));
    expect(screen.getByLabelText("Account value 5")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Add value" })).not.toBeInTheDocument();
    expect(screen.getByText("You can preview up to 5 values.")).toBeInTheDocument();
  });

  it("shows a preview 400's errors under the form fields", async () => {
    renderFees(feeUser(), routes, "/fees/advisory/new", (request) =>
      request.method === "POST" && request.url.endsWith("/preview")
        ? problem(400, {
            errors: {
              "Bands[1].RatePercent": ["The rate must be between 0 and 100 with at most 4 decimals."],
              "Values[2]": ["Each value must be above 0 with at most 4 decimals."],
            },
          })
        : undefined,
    );
    await fillSchedule();

    expect(
      await fieldOf("Band 2 rate (%)").findByText("The rate must be between 0 and 100 with at most 4 decimals."),
    ).toBeInTheDocument();
    expect(fieldOf("Account value 3").getByText("Each value must be above 0 with at most 4 decimals.")).toBeInTheDocument();
  });

  it.each([
    ["TenantAdmin", feeUser()],
    ["Adviser", adviser()],
  ])("previews the stored row on the detail page for %s", async (_label, me) => {
    const { requests } = renderFees(me, routes, `/fees/advisory/${id}`, answerPreviews);

    const table = await screen.findByRole("table", { name: "Fee preview" });
    expect(within(table).getByText("7,250.00 NZD")).toBeInTheDocument();
    const [sent] = previews(requests);
    expect(await sent.json()).toEqual({
      currency: "NZD",
      bands: [
        { from: 0, ratePercent: 1 },
        { from: 500000, ratePercent: 0.75 },
      ],
      values: [100000, 500000, 1000000],
    });
  });
});

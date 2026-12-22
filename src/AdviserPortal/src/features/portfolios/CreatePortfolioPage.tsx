import { type FormEvent, useState } from "react";
import { useNavigate } from "react-router";
import { FieldRow, FormActions, Messages, Page, PageHeading, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { useGetInstrumentsQuery } from "@/features/instruments/instrumentsApi";
import { text } from "@/features/dueDiligence/formFields";
import { noProblems, problemsOf } from "@/features/dueDiligence/problems";
import {
  namesOfTheList,
  PortfolioPurposeFields,
  purposeFields,
  useFirmRiskProfiles,
  type PurposeDraft,
} from "@/features/portfolios/PortfolioPurposeFields";
import { useCreatePortfolioMutation, type CreatePortfolioBody } from "@/features/portfolios/portfoliosApi";

type DraftLine = {
  key: string;
  instrumentId: string;
  weight: string;
};

function optionalNumber(value: string): number | undefined {
  if (value.trim() === "") {
    return undefined;
  }
  return Number(value);
}

function lineMessages(lines: DraftLine[], activeIds: ReadonlySet<string>): string[] {
  const messages: string[] = [];
  const seen = new Set<string>();
  let cents = 0;
  let weightsValid = true;
  for (const line of lines) {
    const weight = Number(line.weight);
    const rounded = Math.round(weight * 100);
    if (line.weight.trim() === "" || !Number.isFinite(weight) || rounded <= 0 || rounded > 10000) {
      weightsValid = false;
    } else {
      cents += rounded;
    }
    if (!line.instrumentId || !activeIds.has(line.instrumentId) || seen.has(line.instrumentId)) {
      messages.push("Choose an active instrument.");
    }
    if (line.instrumentId) {
      seen.add(line.instrumentId);
    }
  }
  if (!weightsValid) {
    messages.push("Each weight must be greater than 0 and no more than 100.");
  } else if (cents !== 10000) {
    messages.push("Weights must total 100.00.");
  }
  return [...new Set(messages)];
}

export function CreatePortfolioPage() {
  const navigate = useNavigate();
  const [name, setName] = useState("");
  const [baseCurrency, setBaseCurrency] = useState("");
  const [lines, setLines] = useState<DraftLine[]>([{ key: "line-1", instrumentId: "", weight: "" }]);
  const [driftAbsolute, setDriftAbsolute] = useState("");
  const [driftRelative, setDriftRelative] = useState("");
  const [minimumTrade, setMinimumTrade] = useState("");
  const [cashResidualPercent, setCashResidualPercent] = useState("");
  const [purpose, setPurpose] = useState<PurposeDraft>({ description: "", objective: "", suitedProfiles: [] });
  const [problems, setProblems] = useState(noProblems);
  const { profiles } = useFirmRiskProfiles();
  const { data: currencies } = useGetCurrenciesQuery();
  const { data: instruments } = useGetInstrumentsQuery();
  const [createPortfolio] = useCreatePortfolioMutation();
  const activeIds = new Set((instruments?.items ?? []).filter((item) => item.isActive).map((item) => item.id));

  function updateLine(key: string, patch: Partial<DraftLine>) {
    setLines((current) => current.map((line) => (line.key === key ? { ...line, ...patch } : line)));
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const refused = lineMessages(lines, activeIds);
    if (refused.length > 0) {
      setProblems({ fields: {}, general: refused });
      return;
    }

    const body: CreatePortfolioBody = {
      name: name.trim(),
      baseCurrency,
      lines: lines.map((line) => ({
        instrumentId: line.instrumentId,
        targetWeight: Number(line.weight),
      })),
    };
    const drift = optionalNumber(driftAbsolute);
    const relative = optionalNumber(driftRelative);
    const minimum = optionalNumber(minimumTrade);
    const residual = optionalNumber(cashResidualPercent);
    if (drift !== undefined) {
      body.driftAbsolute = drift;
    }
    if (relative !== undefined) {
      body.driftRelative = relative;
    }
    if (minimum !== undefined) {
      body.minimumTrade = minimum;
    }
    if (residual !== undefined) {
      body.cashResidualPercent = residual;
    }
    const description = text(purpose.description);
    const objective = text(purpose.objective);
    const suitedProfiles = namesOfTheList(profiles ?? [], purpose.suitedProfiles);
    if (description !== null) {
      body.description = description;
    }
    if (objective !== null) {
      body.objective = objective;
    }
    if (suitedProfiles.length > 0) {
      body.suitedProfiles = suitedProfiles;
    }

    try {
      const created = await createPortfolio(body).unwrap();
      void navigate(`/portfolios/${created.id}`);
    } catch (error: unknown) {
      setProblems(problemsOf(error, purposeFields));
    }
  }

  return (
    <Page className="max-w-lg">
      <PageHeading title="New portfolio" />
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <TextField id="portfolio-name" width="long" label="Name" value={name} onChange={(event) => setName(event.target.value)} required />
            <SelectField
              id="portfolio-base-currency"
              width="short"
              label="Base currency"
              value={baseCurrency}
              onChange={(event) => setBaseCurrency(event.target.value)}
              required
            >
              <SelectItem value="">Select a currency</SelectItem>
              {(currencies ?? []).map((item) => (
                <SelectItem key={item.code} value={item.code}>
                  {item.code}
                </SelectItem>
              ))}
            </SelectField>
            {lines.map((line, index) => (
              <FieldRow key={line.key}>
                <SelectField
                  id={`portfolio-instrument-${line.key}`}
                  width="long"
                  label="Instrument"
                  value={line.instrumentId}
                  onChange={(event) => updateLine(line.key, { instrumentId: event.target.value })}
                >
                  <SelectItem value="">Select an instrument</SelectItem>
                  {(instruments?.items ?? []).map((item) => (
                    <SelectItem key={item.id} value={item.id}>
                      {item.symbol}
                    </SelectItem>
                  ))}
                </SelectField>
                <TextField
                  id={`portfolio-weight-${line.key}`}
                  width="short"
                  label="Weight"
                  value={line.weight}
                  onChange={(event) => updateLine(line.key, { weight: event.target.value })}
                  inputMode="decimal"
                  required
                />
                {index > 0 ? (
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() => setLines((current) => current.filter((item) => item.key !== line.key))}
                  >
                    Remove line
                  </Button>
                ) : null}
              </FieldRow>
            ))}
            <Button
              type="button"
              variant="outline"
              onClick={() =>
                setLines((current) => [...current, { key: `line-${current.length + 1}`, instrumentId: "", weight: "" }])
              }
            >
              Add line
            </Button>
            <TextField
              id="portfolio-drift-absolute"
              width="short"
              label="Drift absolute"
              value={driftAbsolute}
              onChange={(event) => setDriftAbsolute(event.target.value)}
              inputMode="decimal"
            />
            <TextField
              id="portfolio-drift-relative"
              width="short"
              label="Drift relative"
              value={driftRelative}
              onChange={(event) => setDriftRelative(event.target.value)}
              inputMode="decimal"
            />
            <TextField
              id="portfolio-minimum-trade"
              label="Minimum trade"
              value={minimumTrade}
              onChange={(event) => setMinimumTrade(event.target.value)}
              inputMode="decimal"
            />
            <TextField
              id="portfolio-cash-residual"
              width="short"
              label="Cash residual"
              value={cashResidualPercent}
              onChange={(event) => setCashResidualPercent(event.target.value)}
              inputMode="decimal"
            />
            <PortfolioPurposeFields draft={purpose} onChange={setPurpose} errors={problems.fields} />
            <FormActions>
              <Button type="submit">Create portfolio</Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Page>
  );
}

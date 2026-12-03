import { type FormEvent, useRef, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { ConflictNotice, FieldRow, FormActions, Messages, Muted, Page, PageHeading, recordLinkClass, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { useGetInstrumentsQuery } from "@/features/instruments/instrumentsApi";
import { problemCode, staleRowVersion } from "@/shared/api/problem";
import {
  useGetAssignedAccountsQuery,
  useGetPortfolioQuery,
  useUpdatePortfolioMutation,
  type PortfolioLine,
} from "@/features/portfolios/portfoliosApi";

type DraftLine = {
  key: string;
  instrumentId: string;
  weight: string;
};

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** P12: only a stale rowVersion shows the conflict notice; any other 409 code shows the server detail. */
function isStaleRowVersion(error: unknown) {
  return problemCode(error) === staleRowVersion;
}

function problemMessages(error: unknown): string[] {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return [];
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string } }).data;
  if (data?.errors) {
    return Object.values(data.errors).flat();
  }
  if (data?.detail) {
    return [data.detail];
  }
  return [];
}

function draftFrom(lines: PortfolioLine[]): DraftLine[] {
  return lines.map((line, index) => ({
    key: `${line.instrumentId}-${index}`,
    instrumentId: line.instrumentId,
    weight: String(line.targetWeight),
  }));
}

function weightsChanged(loaded: PortfolioLine[], draft: DraftLine[]) {
  if (loaded.length !== draft.length) {
    return true;
  }
  return loaded.some(
    (line, index) =>
      line.instrumentId !== draft[index]?.instrumentId || Number(line.targetWeight) !== Number(draft[index]?.weight),
  );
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
    if (!line.instrumentId || (activeIds.size > 0 && !activeIds.has(line.instrumentId)) || seen.has(line.instrumentId)) {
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

/**
 * adviser-portal-page-structure PS31; adviser-portal-portfolios P3, P12: the form of the name and the target lines of a
 * portfolio, at `/portfolios/:id/edit`. It returns to the page of the portfolio after Save.
 */
export function PortfolioEditPage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const portfolio = useGetPortfolioQuery(id ?? "", { skip: !id });
  const assigned = useGetAssignedAccountsQuery(id ?? "", { skip: !id });
  const instruments = useGetInstrumentsQuery();
  const [updatePortfolio] = useUpdatePortfolioMutation();
  const [name, setName] = useState("");
  const [lines, setLines] = useState<DraftLine[]>([]);
  const [syncedId, setSyncedId] = useState<string | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const [conflict, setConflict] = useState(false);
  const lineSeq = useRef(0);

  if (portfolio.data && syncedId !== portfolio.data.id) {
    setName(portfolio.data.name);
    setLines(draftFrom(portfolio.data.lines));
    setSyncedId(portfolio.data.id);
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const current = portfolio.data;
    if (!current) {
      return;
    }
    const activeIds = new Set((instruments.data?.items ?? []).filter((item) => item.isActive).map((item) => item.id));
    const problems = lineMessages(lines, activeIds);
    if (problems.length > 0) {
      setMessages(problems);
      return;
    }
    if (weightsChanged(current.lines, lines) && (assigned.data?.length ?? 0) > 0) {
      if (!window.confirm("This will propose a rebalance for every account assigned to this portfolio. Nothing is traded until each proposal is confirmed. Continue?")) {
        return;
      }
    }
    try {
      const result = await updatePortfolio({
        id: current.id,
        body: {
          rowVersion: current.rowVersion,
          name: name.trim(),
          lines: lines.map((line) => ({
            instrumentId: line.instrumentId,
            targetWeight: Number(line.weight),
          })),
        },
      }).unwrap();
      setConflict(false);
      setMessages([]);
      // PS31: the form returns to the page, which says when the save queued proposals.
      void navigate(`/portfolios/${current.id}`, {
        state: { queued: Boolean(result && typeof result === "object" && "jobId" in result) },
      });
    } catch (error: unknown) {
      if (isStaleRowVersion(error)) {
        setConflict(true);
        setMessages([]);
        void portfolio.refetch();
        return;
      }
      setConflict(false);
      setMessages(problemMessages(error));
    }
  }

  if (isNotFound(portfolio.error)) {
    return <Muted>Not found</Muted>;
  }

  if (portfolio.isLoading || assigned.isLoading || !portfolio.data || !assigned.data || lines.length === 0) {
    return <Muted>Loading…</Muted>;
  }

  const data = portfolio.data;
  const activeInstruments = instruments.data?.items ?? [];

  return (
    <Page>
      <PageHeading
        title="Edit portfolio"
        description={
          <Link to={`/portfolios/${data.id}`} className={recordLinkClass}>
            Back to the portfolio
          </Link>
        }
      />
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={messages} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <TextField id="portfolio-name" width="long" label="Name" value={name} onChange={(event) => setName(event.target.value)} required />
            {lines.map((line) => (
              <FieldRow key={line.key}>
                <SelectField
                  id={`portfolio-instrument-${line.key}`}
                  width="long"
                  label="Instrument"
                  value={line.instrumentId}
                  onChange={(event) =>
                    setLines((current) =>
                      current.map((item) => (item.key === line.key ? { ...item, instrumentId: event.target.value } : item)),
                    )
                  }
                >
                  <SelectItem value="">Select an instrument</SelectItem>
                  {activeInstruments.map((item) => (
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
                  onChange={(event) =>
                    setLines((current) =>
                      current.map((item) => (item.key === line.key ? { ...item, weight: event.target.value } : item)),
                    )
                  }
                  inputMode="decimal"
                />
                {lines.length > 1 ? (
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
              onClick={() => {
                lineSeq.current += 1;
                const key = `line-${lineSeq.current}`;
                setLines((current) => [...current, { key, instrumentId: "", weight: "" }]);
              }}
            >
              Add line
            </Button>
            <FormActions>
              <Button type="submit">Save</Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Page>
  );
}

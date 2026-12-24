import { useSearchParams } from "react-router";
import { FilterBar, Muted, Page, PageHeading, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { type Choice, disclosureStates, outcomes, profileMatches, statuses } from "@/features/advice/adviceRecordLabels";
import { useGetAdviceRecordsQuery } from "@/features/advice/adviceRecordsApi";
import { RecordsTable } from "@/features/advice/AdviceRecordsSection";
import { Pager } from "@/shared/components/Pager";

/** The filters, by the name the address and the call both use. */
const filters: { name: "status" | "decision" | "profileMatch" | "disclosure"; label: string; choices: Choice[] }[] = [
  { name: "status", label: "Status", choices: statuses },
  { name: "decision", label: "Decision", choices: [{ value: "None", label: "None recorded" }, ...outcomes] },
  { name: "profileMatch", label: "Profile match", choices: profileMatches },
  { name: "disclosure", label: "Disclosure", choices: disclosureStates },
];

/** adviser-portal-advice-records "The records of the firm" (AR16): the records in the caller's scope, with no action. */
export function AdviceRecordsPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const chosen = Object.fromEntries(
    // A value the select does not have filters by nothing.
    filters.map(({ name, choices }) => [name, choices.some((choice) => choice.value === params.get(name)) ? (params.get(name) ?? "") : ""]),
  ) as Record<(typeof filters)[number]["name"], string>;
  const filtered = Object.values(chosen).some((value) => value !== "");
  const { data, isError } = useGetAdviceRecordsQuery({ ...chosen, page }, { refetchOnMountOrArgChange: true });

  function setParam(name: string, value: string) {
    const updated = new URLSearchParams(params);
    if (value) {
      updated.set(name, value);
    } else {
      updated.delete(name);
    }
    if (name !== "page") {
      updated.set("page", "1");
    }
    setParams(updated);
  }

  return (
    <Page>
      <PageHeading title="Advice records" />
      <FilterBar>
        {filters.map(({ name, label, choices }) => (
          <SelectField key={name} id={`advice-records-${name}`} label={label} value={chosen[name]} onChange={(event) => setParam(name, event.target.value)}>
            <SelectItem value="">All</SelectItem>
            {choices.map((choice) => (
              <SelectItem key={choice.value} value={choice.value}>
                {choice.label}
              </SelectItem>
            ))}
          </SelectField>
        ))}
      </FilterBar>
      {chosen.disclosure ? (
        <Muted>
          Given and withdrawn records by what they kept on the day of the advice; records in preparation by how it is now.
        </Muted>
      ) : null}
      {isError ? <Muted>The advice records could not be read.</Muted> : null}
      {data && data.items.length > 0 ? <RecordsTable records={data.items} withCustomer /> : null}
      {data && data.items.length === 0 ? (
        <Card>
          <CardContent className="flex flex-wrap items-center gap-3">
            <Muted>{filtered ? "No advice record matches these filters." : "No advice record yet."}</Muted>
            {filtered ? (
              <Button type="button" variant="outline" size="sm" onClick={() => setParams(new URLSearchParams({ page: "1" }))}>
                Clear filters
              </Button>
            ) : null}
          </CardContent>
        </Card>
      ) : null}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={(next) => setParam("page", String(next))} />
    </Page>
  );
}

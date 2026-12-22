import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { ConflictNotice, ErrorNotice, FormActions, Messages, Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { text } from "@/features/dueDiligence/formFields";
import { isConflict, isNotFound, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import {
  namesOfTheList,
  PortfolioPurposeFields,
  purposeFields,
  useFirmRiskProfiles,
  type PurposeDraft,
} from "@/features/portfolios/PortfolioPurposeFields";
import { useGetPortfolioQuery, useSetPortfolioPurposeMutation } from "@/features/portfolios/portfoliosApi";

/**
 * adviser-portal-portfolios P23, P24: the form of what a portfolio is for, at `/portfolios/:id/purpose`. It returns to
 * the page of the portfolio after Save. Nothing is traded, so it asks for no confirmation.
 */
export function PortfolioPurposePage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const portfolio = useGetPortfolioQuery(id ?? "", { skip: !id });
  const { profiles, isError } = useFirmRiskProfiles();
  const [setPurpose, { isLoading: isSaving }] = useSetPortfolioPurposeMutation();
  const [draft, setDraft] = useState<PurposeDraft>({ description: "", objective: "", suitedProfiles: [] });
  const [syncedId, setSyncedId] = useState<string | null>(null);
  const [problems, setProblems] = useState(noProblems);
  const [conflict, setConflict] = useState(false);

  // As the edit form: what was typed stays when a conflict reads the portfolio again.
  if (portfolio.data && syncedId !== portfolio.data.id) {
    setDraft({
      description: portfolio.data.description ?? "",
      objective: portfolio.data.objective ?? "",
      suitedProfiles: portfolio.data.suitedProfiles.map((profile) => profile.name),
    });
    setSyncedId(portfolio.data.id);
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const current = portfolio.data;
    if (!current || !profiles) {
      return;
    }
    try {
      await setPurpose({
        id: current.id,
        body: {
          description: text(draft.description),
          objective: text(draft.objective),
          suitedProfiles: namesOfTheList(profiles, draft.suitedProfiles),
          rowVersion: current.rowVersion,
        },
      }).unwrap();
      void navigate(`/portfolios/${current.id}`);
    } catch (error: unknown) {
      if (isConflict(error)) {
        setConflict(true);
        setProblems(noProblems);
        void portfolio.refetch();
        return;
      }
      setConflict(false);
      setProblems(problemsOf(error, purposeFields));
    }
  }

  if (isNotFound(portfolio.error)) {
    return <Muted>Not found</Muted>;
  }

  // Without the firm's list a save would take every suited profile away, so there is no form.
  if (isError) {
    return <ErrorNotice>The risk profiles of your firm could not be loaded.</ErrorNotice>;
  }

  if (!portfolio.data || !profiles) {
    return <Muted>Loading…</Muted>;
  }

  const data = portfolio.data;

  return (
    <Page className="max-w-lg">
      <PageHeading
        title="What it is for"
        description={
          <Link to={`/portfolios/${data.id}`} className={recordLinkClass}>
            Back to {data.name}
          </Link>
        }
      />
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
            <PortfolioPurposeFields
              draft={draft}
              onChange={setDraft}
              offList={data.suitedProfiles.filter((profile) => !profile.onList).map((profile) => profile.name)}
              errors={problems.fields}
            />
            <FormActions>
              <Button type="submit" disabled={isSaving}>
                Save
              </Button>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Page>
  );
}

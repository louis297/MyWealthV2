import { type FormEvent, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { ErrorNotice, FormActions, Messages, Muted, Page, PageHeading } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import type { StatementWritten } from "@/features/disclosure/AdviserStatementSection";
import { type AdviserStatement, useGetAdviserStatementQuery, useWriteAdviserStatementMutation } from "@/features/disclosure/disclosureApi";
import { YesNoField } from "@/features/disclosure/YesNoField";
import { Hint, text, TextAreaField } from "@/features/dueDiligence/formFields";
import { isConflict, isNotFound, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { cn } from "cn";

/** advice-disclosure R13. */
const reliabilityMaxLength = 2000;

const fields = ["FinancialAdviser", "Reliability", "Material"];

/** The form over the version it was read from: a version that a colleague writes meanwhile does not change it (DS9). */
function StatementForm({ current }: { current: AdviserStatement }) {
  const navigate = useNavigate();
  const [write, writing] = useWriteAdviserStatementMutation();
  const [financialAdviser, setFinancialAdviser] = useState(current.financialAdviser);
  const [reliability, setReliability] = useState(current.reliability ?? "");
  const [material, setMaterial] = useState<boolean | null>(current.version === 0 ? true : null);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [overtaken, setOvertaken] = useState(false);
  const { adviser } = current;
  const adviserPage = `/advisers/${adviser.id}`;
  const answered = financialAdviser !== null && material !== null;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (financialAdviser === null || material === null) {
      return;
    }
    setProblems(noProblems);
    setOvertaken(false);
    try {
      const body = { replaces: current.version, financialAdviser, reliability: text(reliability), material };
      await write({ adviserId: adviser.id, body }).unwrap();
      const state: StatementWritten = { statementVersion: current.version + 1 };
      void navigate(adviserPage, { state });
    } catch (error: unknown) {
      if (isConflict(error)) {
        setOvertaken(true);
        return;
      }
      setProblems(problemsOf(error, fields));
    }
  }

  return (
    <Page className="max-w-2xl">
      <PageHeading title={current.version === 0 ? `First statement about ${adviser.name}` : `New version of the statement about ${adviser.name}`} />
      {overtaken ? (
        <ErrorNotice>
          Someone wrote a new version while this form was open. Open the adviser&apos;s page and make your change again.{" "}
          <Link to={adviserPage} className="underline underline-offset-4">
            {adviser.name}
          </Link>
        </ErrorNotice>
      ) : null}
      <Messages messages={problems.general} />
      <Card>
        <CardContent>
          <form className="flex flex-col gap-6" onSubmit={(event) => void onSubmit(event)}>
            <YesNoField
              question={`Is ${adviser.name} a financial adviser who gives advice on behalf of your firm?`}
              value={financialAdviser}
              messages={problems.fields.FinancialAdviser}
              onChange={setFinancialAdviser}
            />
            <div className="flex flex-col gap-2">
              <TextAreaField
                id="adviser-statement-reliability"
                label="Reliability events"
                hint="Each reliability event that happened to this person, with enough detail to identify it and its date. Leave it empty when your firm states none."
                maxLength={reliabilityMaxLength}
                value={reliability}
                messages={problems.fields.Reliability}
                onChange={setReliability}
              />
              <Hint>This is information about a person. Every customer who is given this statement reads it.</Hint>
            </div>
            {current.version === 0 ? (
              <p className="text-sm">A first statement always counts as a change.</p>
            ) : (
              <YesNoField
                question="Does this version change the statement materially?"
                hint="Yes: a customer who was given the earlier statement then reads as changed, until they are given this one. No: nothing is asked of anyone. An event that leaves the text only because its 5 years have passed is one case for No."
                value={material}
                messages={problems.fields.Material}
                onChange={setMaterial}
              />
            )}
            <div className="flex flex-col gap-2">
              <FormActions>
                <Button type="submit" disabled={!answered || writing.isLoading}>
                  Save
                </Button>
                <Link to={adviserPage} className={cn(buttonVariants({ variant: "outline" }))}>
                  Cancel
                </Link>
              </FormActions>
              <Muted>A version is never changed or removed. A correction is another version.</Muted>
            </div>
          </form>
        </CardContent>
      </Card>
    </Page>
  );
}

/** adviser-portal-disclosure "The form of a new version" (DS8, DS9). What was typed is held here and nowhere else (DS32). */
export function AdviserStatementFormPage() {
  const { id = "" } = useParams();
  const read = useGetAdviserStatementQuery({ adviserId: id }, { refetchOnMountOrArgChange: true });
  // The version the form starts from: the first answer of this visit, not one that is still in the cache.
  const [current, setCurrent] = useState<AdviserStatement | null>(null);
  if (!current && read.data && !read.isFetching) {
    setCurrent(read.data);
  }

  if (!current) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The adviser statement could not be read." : "Loading…"}</Muted>;
  }
  return <StatementForm current={current} />;
}

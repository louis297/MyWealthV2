import { type FormEvent, useState } from "react";
import { Link, useNavigate } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { text } from "@/features/dueDiligence/formFields";
import { noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { ChoiceField, FirmTextField } from "@/features/fundLimits/formFields";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import { useRecordLimitBreachMutation } from "@/features/fundLimits/fundLimitsApi";
import { FormPart } from "@/features/managedFunds/formParts";
import { utcDate } from "@/shared/time/days";
import { cn } from "cn";

const groups = [
  { value: "InvestmentPolicy", words: "A limit of the investment policy" },
  { value: "PieRequirement", words: "A requirement of a PIE" },
];

/**
 * adviser-portal-fund-limits "Record a breach" (FL13): a breach that the platform cannot measure. It is offered for a fund with no unit and
 * for a Closed fund too, as the server takes it.
 */
export function LimitBreachFormPage() {
  const { fund, base } = useFundLimitsPage();
  const navigate = useNavigate();
  const [record] = useRecordLimitBreachMutation();
  const [group, setGroup] = useState("");
  const [title, setTitle] = useState("");
  const [description, setDescription] = useState("");
  const [firstDay, setFirstDay] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      const body = { group, title: title.trim(), description: description.trim(), firstDay: text(firstDay) };
      const { id } = await record({ fundId: fund.id, body }).unwrap();
      void navigate(`${base}/breaches/${id}`);
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["Group", "Title", "Description", "FirstDay"]));
      setBusy(false);
    }
  }

  return (
    <Section title="Record a breach">
      <Muted>
        Record a breach of a limit that the platform does not measure. The platform measures the ranges of the target investment mix, the
        number of investors and the largest investor&apos;s share of the units, and nothing else.
      </Muted>
      <Card>
        <CardContent>
          <form className="flex flex-col gap-4" noValidate onSubmit={(event) => void onSubmit(event)}>
            <ChoiceField
              name="breach-group" label="Group" options={groups} value={group} messages={problems.fields.Group} onChange={setGroup}
              hints={[
                "A breach of an investment policy limit is printed in the Limit Breach Report of each quarter it was open in. A breach of a PIE requirement is listed on each quarter end it was open on.",
              ]}
            />
            <FormPart messages={problems.fields.Title}>
              <TextField id="breach-title" width="full" label="Title" maxLength={200} value={title} onChange={(event) => setTitle(event.target.value)} />
            </FormPart>
            <FirmTextField
              id="breach-description" label="Description" maxLength={2000} value={description} messages={problems.fields.Description} onChange={setDescription}
            />
            <FormPart messages={problems.fields.FirstDay}>
              <TextField
                id="breach-first-day" width="short" type="date" label="First day" min={fund.startDate} max={utcDate()} value={firstDay}
                onChange={(event) => setFirstDay(event.target.value)}
              />
            </FormPart>
            <Muted>The breach is open until a person ends it. It can be withdrawn, and never deleted.</Muted>
            <Messages messages={problems.general} />
            <FormActions>
              <Button type="submit" disabled={busy}>Save</Button>
              <Link to={base} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
            </FormActions>
          </form>
        </CardContent>
      </Card>
    </Section>
  );
}

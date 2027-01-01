import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isConflict, isNotFound, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { type FundTaxSettings, useSetFundIrdNumberMutation } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { notSet } from "@/features/fundTax/fundTaxText";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { FormPart } from "@/features/managedFunds/formParts";
import { waitsClass } from "@/features/managedFunds/fundText";

/** The one field. A refusal of what was typed stays in the form; after any other answer of `send` the form closes. */
function NumberForm({ start, send, onClose }: { start: string; send: (irdNumber: string) => Promise<void>; onClose: () => void }) {
  const [text, setText] = useState(start);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      await send(text.trim());
      onClose();
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["IrdNumber"]));
      setBusy(false);
    }
  }

  return (
    <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
      <FormPart messages={problems.fields.IrdNumber} hints={["8 or 9 digits. Spaces and hyphens may be typed."]}>
        <TextField id="fund-ird-number" label="IRD number" autoComplete="off" value={text} onChange={(event) => setText(event.target.value)} />
      </FormPart>
      <Messages messages={problems.general} />
      <FormActions>
        <Button type="submit" disabled={busy}>Save</Button>
        <Button type="button" variant="outline" onClick={onClose}>Cancel</Button>
      </FormActions>
    </form>
  );
}

/**
 * adviser-portal-fund-tax-statements "The IRD number of a fund" (TS22, TS23), on the tab Overview of a fund with tax settings. Its write
 * is allowed in every state of them and for a Closed fund, which the form of the settings is not (point 9).
 */
export function FundIrdNumber({ settings }: { settings: FundTaxSettings }) {
  const { fund, mayWrite, readAgain } = useFundTaxPage();
  const [put] = useSetFundIrdNumberMutation();
  const [open, setOpen] = useState<"form" | "remove" | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const { irdNumber, rowVersion } = settings;

  /** A 409 and a 404 say that the settings are not as they were read: the tab is read again, and nothing stays open. */
  async function send(number: string | null) {
    try {
      await put({ fundId: fund.id, body: { irdNumber: number, rowVersion } }).unwrap();
    } catch (error: unknown) {
      if (!isConflict(error) && !isNotFound(error)) {
        throw error;
      }
      setMessages(isConflict(error) ? ["Someone else changed the tax settings."] : []);
      readAgain();
    }
  }

  function start(what: "form" | "remove") {
    setMessages([]);
    setOpen(what);
  }

  const actions = mayWrite && open !== "form" ? (
    <div className="flex gap-2">
      <Button type="button" size="sm" variant="outline" onClick={() => start("form")}>{irdNumber === null ? "Set" : "Change"}</Button>
      {irdNumber === null ? null : <Button type="button" size="sm" variant="outline" onClick={() => start("remove")}>Remove</Button>}
    </div>
  ) : null;
  return (
    <Section title="IRD number of the fund" actions={actions}>
      <Messages messages={messages} />
      <Card>
        <CardContent className="flex flex-col gap-3">
          {open === "form" ? (
            <NumberForm start={irdNumber ?? ""} send={send} onClose={() => setOpen(null)} />
          ) : (
            <p className="text-sm tabular-nums">{irdNumber ?? <span className={waitsClass}>{notSet}</span>}</p>
          )}
          <Muted>
            The number Inland Revenue gave this fund. It is printed on every document a unit holder gets, and no file for Inland Revenue is
            made without it. The platform checks its check digit and nothing else.
          </Muted>
        </CardContent>
      </Card>
      {open === "remove" ? (
        <FundDialog
          title="Remove the IRD number of the fund?"
          sentences={["No file for Inland Revenue can be made while the fund has no IRD number."]}
          action="Remove"
          send={() => send(null)}
          onClose={() => setOpen(null)}
        />
      ) : null}
    </Section>
  );
}

import { useId, useState } from "react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";
import { localDay } from "@/features/dueDiligence/dueDiligenceLabels";
import { FieldMessages, type Problems } from "@/features/dueDiligence/problems";
import type { MonitoringAlert } from "@/features/monitoring/monitoringApi";
import { ruleLabel } from "@/features/monitoring/monitoringLabels";

const outcomes = [
  {
    value: "Explained",
    label: "Explained",
    sentence: "What your firm knows of the customer accounts for what the alert shows. Nothing follows on the platform.",
  },
  {
    value: "Unexplained",
    label: "Not explained",
    sentence:
      "It does not. The customer's due diligence record becomes due for review, when it is approved. This does not say that your firm suspects anything.",
  },
];

/**
 * adviser-portal-account-monitoring "Close": the alerts it closes, each by its rule and its day; the two outcomes with
 * nothing preselected (R22 to R24); and a required note. The note is held here and nowhere else (AM15).
 */
export function CloseAlertsDialog({
  alerts,
  busy,
  problems,
  onConfirm,
  onClose,
}: {
  alerts: MonitoringAlert[];
  busy?: boolean;
  problems: Problems;
  onConfirm: (outcome: string, note: string) => void;
  onClose: () => void;
}) {
  const id = useId();
  const [outcome, setOutcome] = useState("");
  const [note, setNote] = useState("");
  const [tried, setTried] = useState(false);

  function confirm() {
    setTried(true);
    const trimmed = note.trim();
    if (!outcome || trimmed.length === 0) {
      return;
    }
    onConfirm(outcome, trimmed);
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{alerts.length === 1 ? "Close the alert" : `Close ${alerts.length} alerts`}</DialogTitle>
          <DialogDescription>One person closes an alert. A closed alert is not opened again. A suspicion is a record of its own, and no outcome names one.</DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-1 text-sm">
          <p className="font-medium">The alerts it closes</p>
          <ul className="list-disc pl-5">
            {alerts.map((alert) => (
              <li key={alert.id}>{`${ruleLabel(alert.rule)}, raised ${localDay(alert.raisedAt)}`}</li>
            ))}
          </ul>
          <FieldMessages messages={problems.fields.Alerts} />
        </div>
        <fieldset className="flex flex-col gap-2">
          <legend className="mb-1 text-sm font-medium">Outcome</legend>
          {outcomes.map((item) => (
            <div key={item.value} className="flex flex-col gap-0.5">
              <div className="flex items-start gap-2 text-sm">
                <input
                  id={`${id}-${item.value}`}
                  type="radio"
                  name={`${id}-outcome`}
                  className="mt-0.5 size-4 shrink-0 accent-primary"
                  checked={outcome === item.value}
                  onChange={() => setOutcome(item.value)}
                />
                <label htmlFor={`${id}-${item.value}`}>{item.label}</label>
              </div>
              <p className="pl-6 text-xs text-muted-foreground">{item.sentence}</p>
            </div>
          ))}
          {tried && !outcome ? <p className="text-sm text-destructive">Choose an outcome.</p> : null}
          <FieldMessages messages={problems.fields.Outcome} />
        </fieldset>
        <div className="flex flex-col gap-2">
          <label htmlFor={`${id}-note`} className="text-sm font-medium">
            Note
          </label>
          <p className="text-xs text-muted-foreground">What you looked at and what you found.</p>
          <Textarea id={`${id}-note`} value={note} maxLength={2000} onChange={(event) => setNote(event.target.value)} />
          {tried && note.trim().length === 0 ? <p className="text-sm text-destructive">Write what you looked at and what you found.</p> : null}
          <FieldMessages messages={problems.fields.Note} />
        </div>
        <FieldMessages messages={problems.general} />
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={busy}>
            Cancel
          </Button>
          <Button onClick={confirm} disabled={busy}>
            Close the alerts
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

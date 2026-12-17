import { useId, useState } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { recordLinkClass, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { SelectItem } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { FieldMessages, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useRaiseAlertMutation } from "@/features/monitoring/monitoringApi";
import { holdsCompliancePermissions } from "@/features/session/roles";

/**
 * adviser-portal-account-monitoring "Tell the firm": an alert by hand (R15) about what a person saw. The caller sees
 * "Sent." and nothing else of it after; a holder of the compliance permissions also gets a link to the alert, which
 * every other caller cannot read (R1, point 3). The note is held in the dialog and nowhere else.
 */
function TellTheFirmDialog({ customerId, onClose }: { customerId: string; onClose: () => void }) {
  const id = useId();
  const me = useAppSelector((state) => state.session.currentUser);
  const accounts = useGetAccountsQuery({ page: 1, customerId });
  const [raise, raising] = useRaiseAlertMutation();
  const [note, setNote] = useState("");
  const [accountId, setAccountId] = useState("");
  const [tried, setTried] = useState(false);
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [sent, setSent] = useState<string | null>(null);

  async function send() {
    setTried(true);
    setProblems(noProblems);
    const trimmed = note.trim();
    if (trimmed.length === 0) {
      return;
    }
    try {
      const answer = await raise({ customerId, accountId: accountId || null, note: trimmed }).unwrap();
      setNote("");
      setSent(answer.id);
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["Note", "AccountId"]));
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Tell the firm</DialogTitle>
          <DialogDescription>
            This goes to the people of your firm who look at alerts. You will not see it again here, and no answer comes back through the platform.
            The customer is not told.
          </DialogDescription>
        </DialogHeader>
        {sent ? (
          <div className="flex flex-col gap-2 text-sm">
            <p>Sent.</p>
            {holdsCompliancePermissions(me) ? (
              <p>
                <Link to={`/monitoring-alerts/${sent}`} className={recordLinkClass}>
                  The alert
                </Link>
              </p>
            ) : null}
          </div>
        ) : (
          <>
            <div className="flex flex-col gap-2">
              <label htmlFor={`${id}-note`} className="text-sm font-medium">
                What you saw
              </label>
              <Textarea id={`${id}-note`} value={note} maxLength={2000} onChange={(event) => setNote(event.target.value)} />
              {tried && note.trim().length === 0 ? <p className="text-sm text-destructive">Write what you saw.</p> : null}
              <FieldMessages messages={problems.fields.Note} />
            </div>
            <div className="flex flex-col gap-2">
              <SelectField id={`${id}-account`} width="long" label="Account" value={accountId} onChange={(event) => setAccountId(event.target.value)}>
                <SelectItem value="">No account in particular</SelectItem>
                {(accounts.data?.items ?? []).map((account) => (
                  <SelectItem key={account.id} value={account.id}>
                    {account.name}
                  </SelectItem>
                ))}
              </SelectField>
              <FieldMessages messages={problems.fields.AccountId} />
            </div>
            <FieldMessages messages={problems.general} />
          </>
        )}
        <DialogFooter>
          {sent ? (
            <Button onClick={onClose}>Done</Button>
          ) : (
            <>
              <Button variant="outline" onClick={onClose} disabled={raising.isLoading}>
                Cancel
              </Button>
              <Button onClick={() => void send()} disabled={raising.isLoading}>
                Send
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/** The button of the header of the customer page, on every tab, for everyone who reads the Customer (point 2). */
export function TellTheFirmButton({ customerId }: { customerId: string }) {
  const [open, setOpen] = useState(false);
  return (
    <>
      <Button type="button" variant="outline" size="sm" onClick={() => setOpen(true)}>
        Tell the firm
      </Button>
      {open ? <TellTheFirmDialog customerId={customerId} onClose={() => setOpen(false)} /> : null}
    </>
  );
}

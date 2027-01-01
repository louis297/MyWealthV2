import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { type TaxProfile, useRemoveCustomerIrdNumberMutation, useStoreCustomerIrdNumberMutation } from "@/features/interest/interestApi";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { FormPart } from "@/features/managedFunds/formParts";
import { formatInstant } from "@/shared/time/instant";

// adviser-portal-fund-tax-statements "The IRD number, on the tab Tax details" (TS25 to TS28). No read gives the number in full, so
// nothing here has it but the field while a person types it.

/** The words of the item "IRD number": whether the firm holds the number, and the last digits of one that is stored. */
function Words({ irdNumberHeld, irdNumber }: TaxProfile) {
  if (!irdNumberHeld) {
    return <>Not held</>;
  }
  if (irdNumber === null) {
    return <>Held by the firm, not stored here</>;
  }
  const { masked, storedBy, storedAt } = irdNumber;
  return (
    <>
      <span>{masked}</span>
      <span className="block text-xs text-muted-foreground">
        {storedBy ? `Stored by ${storedBy.name}, ${formatInstant(storedAt)}` : `Stored ${formatInstant(storedAt)}`}
      </span>
    </>
  );
}

/** The item with its actions. `onForm` opens the form, which stands under the grid. Without it the form is open. */
export function CustomerIrdNumberItem({ customerId, profile, onForm }: { customerId: string; profile: TaxProfile; onForm?: () => void }) {
  const [remove] = useRemoveCustomerIrdNumberMutation();
  const [isAsking, setIsAsking] = useState(false);
  const stored = profile.irdNumber !== null;
  return (
    <div className="flex flex-col items-start gap-2">
      <div><Words {...profile} /></div>
      {!profile.irdNumberHeld ? (
        <Muted>To store the number, first record that the firm holds it.</Muted>
      ) : onForm ? (
        <div className="flex flex-wrap gap-2">
          <Button type="button" size="sm" variant="outline" onClick={onForm}>{stored ? "Change" : "Store the number"}</Button>
          {stored ? <Button type="button" size="sm" variant="outline" onClick={() => setIsAsking(true)}>Remove</Button> : null}
        </div>
      ) : null}
      {isAsking ? (
        <FundDialog
          title="Remove the stored IRD number?"
          sentences={[
            'The firm\'s files for Inland Revenue then write this customer with 000000000. "The firm holds the IRD number" stays as it is.',
          ]}
          action="Remove"
          send={() => remove(customerId).unwrap()}
          onClose={() => setIsAsking(false)}
        />
      ) : null}
    </div>
  );
}

/** TS27: one field, empty also on "Change". What was typed goes with the form. */
export function CustomerIrdNumberForm({ customerId, onClose }: { customerId: string; onClose: () => void }) {
  const [text, setText] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [store, { isLoading }] = useStoreCustomerIrdNumberMutation();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    try {
      await store({ customerId, irdNumber: text }).unwrap();
      onClose();
    } catch (error: unknown) {
      setProblems(problemsOf(error, ["IrdNumber"]));
    }
  }

  return (
    <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
      <Muted>
        8 or 9 digits. The number is checked by its check digit when it is saved. From then on every page shows its last four digits only, to
        everyone. It is printed in full on this customer&apos;s Fund Tax Statement and Fund Exit Notice, and in the certificates file the firm
        makes for Inland Revenue.
      </Muted>
      <FormPart messages={problems.fields.IrdNumber}>
        <TextField id="customer-ird-number" label="IRD number" autoComplete="off" value={text} onChange={(event) => setText(event.target.value)} />
      </FormPart>
      <Messages messages={problems.general} />
      <FormActions>
        <Button type="submit" disabled={isLoading}>Save</Button>
        <Button type="button" variant="outline" onClick={onClose}>Cancel</Button>
      </FormActions>
    </form>
  );
}

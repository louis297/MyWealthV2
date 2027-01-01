import { useState } from "react";
import { Link, useLocation } from "react-router";
import { Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { type TargetMix, useGetTargetMixesQuery, useRemoveTargetMixMutation } from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { mixFrom, mixOfToday, mixStateWords } from "@/features/fundUpdates/fundUpdateText";
import { MixRowsTable } from "@/features/fundUpdates/MixRowsTable";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { cn } from "cn";

function Mix({ mix, ofToday, onRemove }: { mix: TargetMix; ofToday: boolean; onRemove: () => void }) {
  const { base, mayChange } = useFundUpdatesPage();
  return (
    <Section
      title={mixFrom(mix)}
      actions={mayChange && mix.state === "Pending" ? (
        <div className="flex items-center gap-3">
          <Link to={`${base}/target-mix/${mix.id}/edit`} className={`${recordLinkClass} text-sm`}>Edit</Link>
          <Button type="button" size="sm" variant="outline" onClick={onRemove}>Remove</Button>
        </div>
      ) : null}
    >
      <div className="flex flex-wrap gap-x-4 gap-y-1 text-sm text-muted-foreground">
        <span>{mixStateWords[mix.state] ?? mix.state}</span>
        {ofToday ? <span className="font-medium text-foreground">The mix of today</span> : null}
      </div>
      <MixRowsTable label={mixFrom(mix)} rows={mix.rows} />
    </Section>
  );
}

/** The sentence of a form that sent the reader here, since the mix that it changed had taken effect. */
function useSentence(): string[] {
  const state = useLocation().state as { message?: string } | null;
  return state?.message ? [state.message] : [];
}

/** adviser-portal-fund-update "Target mix" (UP28, UP29): the target investment mixes of the fund, the first one first. */
export function TargetMixTab() {
  const { fund, base, mayChange } = useFundUpdatesPage();
  const { data, isError, refetch } = useGetTargetMixesQuery(fund.id, { refetchOnMountOrArgChange: true });
  const [remove] = useRemoveTargetMixMutation();
  const [removing, setRemoving] = useState<TargetMix | null>(null);
  const messages = useSentence();
  const today = mixOfToday(data?.items ?? []);

  async function onRemove(mixId: string) {
    try {
      await remove({ fundId: fund.id, mixId }).unwrap();
    } catch (error: unknown) {
      // The mix may have taken effect or be gone since it was read.
      void refetch();
      throw error;
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-3">
        <Messages messages={messages} />
        <Muted>
          The target investment mix is what your firm states that the fund aims at, by asset category. A range beside a target is a limit:
          the platform checks each day what the fund holds against each range, and against nothing else of a mix. A mix with no range is
          checked against nothing.
        </Muted>
        {mayChange && data ? (
          <div>
            <Link to={`${base}/target-mix/new`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>
              {data.items.length === 0 ? "State the target mix" : "New target mix from a day"}
            </Link>
          </div>
        ) : null}
      </div>
      {!data ? (
        <Muted>{isError ? "The target mixes could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>No target investment mix is stated. A document prints &quot;Not stated&quot;, and no range is checked.</Muted>
      ) : (
        <>
          {data.items.map((mix) => <Mix key={mix.id} mix={mix} ofToday={mix === today} onRemove={() => setRemoving(mix)} />)}
          <Muted>A mix in effect is never changed. A change is made by a new mix from a day to come.</Muted>
        </>
      )}
      {removing ? (
        <FundDialog
          title={`Remove the target mix from ${removing.effectiveFrom}?`}
          sentences={["The mix before it stays in effect."]}
          action="Remove"
          send={() => onRemove(removing.id)}
          onClose={() => setRemoving(null)}
        />
      ) : null}
    </div>
  );
}

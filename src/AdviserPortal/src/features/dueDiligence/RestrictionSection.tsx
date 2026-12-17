import { useState } from "react";
import { useAppSelector } from "@/app/hooks";
import { Messages, Muted, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { useGetCustomerQuery } from "@/features/customers/customersApi";
import {
  useGetRestrictionsQuery,
  useLiftRestrictionMutation,
  useRestrictCustomerMutation,
  type Restriction,
} from "@/features/dueDiligence/dueDiligenceApi";
import { AttentionText } from "@/features/dueDiligence/dueDiligenceParts";
import { problemsOf } from "@/features/dueDiligence/problems";
import { TextDialog } from "@/features/dueDiligence/TextDialog";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-due-diligence "Restriction": the notice that everyone sees, from the Customer item. */
export function RestrictionNotice({ customerId }: { customerId: string }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const customer = useGetCustomerQuery(customerId, { skip: !customerId });
  if (!customer.data?.restricted) {
    return null;
  }
  return (
    <div className="flex flex-col gap-1 rounded-lg border border-status-attention bg-status-attention p-3 text-sm">
      <p className="text-status-attention-foreground">
        This customer is restricted. No new Custodial account, receipt, buy order, rebalance or transfer in is taken.
        Withdrawals, sell orders, transfers out and an account closure go on.
      </p>
      {!holdsCompliancePermissions(me) ? (
        <p className="text-status-attention-foreground">A firm administrator can lift the restriction.</p>
      ) : null}
    </div>
  );
}

function RestrictionLines({ restriction }: { restriction: Restriction }) {
  return (
    <div className="flex flex-col gap-1">
      <p className="text-sm">{restriction.reason}</p>
      <p className="text-xs text-muted-foreground">
        Set by {restriction.setBy.name} on {formatInstant(restriction.setAt)}
      </p>
      {restriction.lifted ? (
        <>
          <p className="text-xs text-muted-foreground">
            Lifted by {restriction.lifted.by.name} on {formatInstant(restriction.lifted.at)}
          </p>
          <p className="text-sm text-muted-foreground">{restriction.lifted.note}</p>
        </>
      ) : null}
    </div>
  );
}

/**
 * adviser-portal-due-diligence "Restriction", for a TenantAdmin (due-diligence-decision R38): the restriction in force
 * with Lift, or Restrict this customer, and the earlier ones. An Adviser sends no such call.
 */
export function RestrictionSection({ customerId }: { customerId: string }) {
  const [page, setPage] = useState(1);
  const restrictions = useGetRestrictionsQuery({ customerId, page }, { refetchOnMountOrArgChange: true });
  const [restrict, restricting] = useRestrictCustomerMutation();
  const [lift, lifting] = useLiftRestrictionMutation();
  const [dialog, setDialog] = useState<"restrict" | "lift" | null>(null);
  const [messages, setMessages] = useState<string[]>([]);

  if (!restrictions.data) {
    return (
      <Section id="restriction" title="Restriction">
        <Muted>{restrictions.isError ? "The restrictions could not be read." : "Loading…"}</Muted>
      </Section>
    );
  }

  const inForce = restrictions.data.items.find((item) => item.lifted === null);
  const earlier = restrictions.data.items.filter((item) => item !== inForce);

  async function run(action: () => Promise<unknown>) {
    setMessages([]);
    try {
      await action();
    } catch (error: unknown) {
      setMessages(problemsOf(error).general);
    }
    setDialog(null);
  }

  return (
    <Section
      id="restriction"
      title="Restriction"
      actions={
        inForce ? null : (
          <Button type="button" variant="outline" size="sm" onClick={() => setDialog("restrict")}>
            Restrict this customer
          </Button>
        )
      }
    >
      <Messages messages={messages} />
      <Card>
        <CardContent className="flex flex-col gap-4">
          {inForce ? (
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div className="flex flex-col gap-1">
                <p className="text-sm">
                  <AttentionText>In force</AttentionText>
                </p>
                <RestrictionLines restriction={inForce} />
              </div>
              <Button type="button" variant="outline" size="sm" onClick={() => setDialog("lift")}>
                Lift
              </Button>
            </div>
          ) : (
            <Muted>No restriction is in force.</Muted>
          )}
          {earlier.map((item) => (
            <RestrictionLines key={item.id} restriction={item} />
          ))}
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={restrictions.data.totalCount} onPage={setPage} />
      <TextDialog
        open={dialog === "restrict"}
        title="Restrict this customer"
        label="Reason"
        sentence="It stops what comes in for this customer and never the way out. It cancels nothing that is under way: cancel live orders and open transfers yourself."
        confirmLabel="Restrict"
        busy={restricting.isLoading}
        onConfirm={(reason) => void run(() => restrict({ customerId, reason }).unwrap())}
        onClose={() => setDialog(null)}
      />
      <TextDialog
        open={dialog === "lift" && inForce !== undefined}
        title="Lift the restriction"
        label="Note"
        sentence="A receipt that went to suspense is not matched again by itself."
        confirmLabel="Lift"
        busy={lifting.isLoading}
        onConfirm={(note) =>
          inForce ? void run(() => lift({ customerId, restrictionId: inForce.id, note }).unwrap()) : undefined
        }
        onClose={() => setDialog(null)}
      />
    </Section>
  );
}

import { type ReactNode } from "react";
import { Link } from "react-router";
import { CustodyTag, recordLinkClass } from "@/components/portal";
import { Card, CardContent, CardHeader } from "@/components/ui/card";
import type { Account } from "@/features/accounts/accountsApi";

/** A card of the account column, with its title as a section title. */
function ColumnCard({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <Card size="sm">
      <CardHeader>
        <h2 className="text-sm font-semibold">{title}</h2>
      </CardHeader>
      <CardContent className="flex flex-col gap-2 text-sm">{children}</CardContent>
    </Card>
  );
}

/** adviser-portal-place-order PO11: the account, its Customer, the custody tag, the type and the currency. */
export function AccountCard({ account }: { account: Account }) {
  return (
    <ColumnCard title="Account">
      <Link to={`/accounts/${account.id}`} className={recordLinkClass}>
        {account.name}
      </Link>
      <Link to={`/customers/${account.customerId}`} className="break-words underline-offset-4 hover:underline">
        {account.customerName}
      </Link>
      <div className="flex flex-wrap items-center gap-2 text-muted-foreground">
        <CustodyTag custodyMode={account.custodyMode} />
        <span>{`${account.type} · ${account.currency}`}</span>
      </div>
    </ColumnCard>
  );
}

/** adviser-portal-place-order "Cash" (PO12–PO14). */
export function CashCard() {
  return <ColumnCard title="Cash" />;
}

/** adviser-portal-place-order "Holdings" (PO15, PO16). */
export function HoldingsCard() {
  return <ColumnCard title="Holdings" />;
}

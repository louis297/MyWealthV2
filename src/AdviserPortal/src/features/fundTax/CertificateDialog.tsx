import type { ReactNode } from "react";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import type { FundTaxYearUnitHolder } from "@/features/fundTax/fundTaxApi";
import { certificateFigures } from "@/features/fundTax/inlandRevenuePositions";

function List({ label, rows }: { label: string; rows: [string, ReactNode][] }) {
  return (
    <section className="flex flex-col gap-2">
      <h3 className="text-sm font-semibold">{label}</h3>
      <dl aria-label={label} className="flex flex-col gap-1 text-sm tabular-nums">
        {rows.map(([name, value]) => (
          <div key={name} className="grid gap-x-4 sm:grid-cols-[1fr_12rem]">
            <dt className="text-muted-foreground">{name}</dt>
            <dd className="wrap-anywhere">{value}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}

/**
 * adviser-portal-fund-tax-statements TS9: a unit holder and their figures as a line of a certificate would hold them, before a file is
 * made. All of it is in the item of the list, so it sends no call, and it has no action.
 */
export function CertificateDialog({ item, onClose }: { item: FundTaxYearUnitHolder; onClose: () => void }) {
  const { holder } = item;
  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent className="max-h-[calc(100dvh-2rem)] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{holder.name}</DialogTitle>
          <p className="text-sm text-muted-foreground">{`What a certificate line of ${item.certificateReference} would hold, read now.`}</p>
        </DialogHeader>
        <List
          label="The holder"
          rows={[
            ["Name", holder.name],
            ["IRD number", holder.irdNumber ?? "None stored: written as 000000000"],
            ["Date of birth", holder.dateOfBirth ?? "None"],
            ["Address", holder.address.length > 0
              ? holder.address.map((line, index) => <span key={index} className="block">{line}</span>)
              : "None: written as Not held"],
            ["Country", holder.country ?? "None"],
            ["Email", holder.email],
          ]}
        />
        <List
          label="The figures"
          rows={[
            ["Rate at the end of the year", `${item.rateAtYearEnd} %`],
            ["Rate changed in the year", item.rateChanged ? "Yes" : "No"],
            ...certificateFigures(item),
          ]}
        />
      </DialogContent>
    </Dialog>
  );
}

import type { ReactNode } from "react";
import { useAppSelector } from "@/app/hooks";
import { localDay } from "@/features/dueDiligence/dueDiligenceLabels";
import { canWriteAdvice } from "@/features/session/roles";

/** The routes under the tab Advice of a Customer. */
export function adviceRoute(customerId: string, rest = "") {
  return `/customers/${customerId}/advice${rest}`;
}

/** Today where the person sits, as a date field takes it. */
export function today() {
  return localDay(new Date().toISOString());
}

/** adviser-portal-advice "Routes": a TenantAdmin and an Adviser may write; a ComplianceOfficer reads. */
export function useMayWriteAdvice() {
  return canWriteAdvice(useAppSelector((state) => state.session.currentUser?.role));
}

/** A text a person typed, with its line breaks. */
export function Prose({ children }: { children: string }) {
  return <p className="max-w-prose text-sm break-words whitespace-pre-line">{children}</p>;
}

/** A part of a section, with its own heading. */
export function Part({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-2">
      <h3 className="text-sm font-medium">{title}</h3>
      {children}
    </div>
  );
}

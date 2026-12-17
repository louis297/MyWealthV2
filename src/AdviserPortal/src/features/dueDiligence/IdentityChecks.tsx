import type { ReactNode } from "react";
import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { EvidenceParty, IdentityCheck } from "@/features/dueDiligence/dueDiligenceApi";
import { checkStatusLabel, documentTypeLabel, legalName, resultWord } from "@/features/dueDiligence/dueDiligenceLabels";
import { failureLabel } from "@/features/screening/screeningLabels";
import { formatInstant } from "@/shared/time/instant";

/** R25: over the table, always. */
export const resultIsNotVerification =
  "A result says whether a source holds what it was sent. It is not a verification: a person of your firm reads the results and records what they verified.";

function times(count: number) {
  return `${count} ${count === 1 ? "time" : "times"}`;
}

/** "Checked": the name and the date of birth the check sent, and its document. */
function documentLine(check: IdentityCheck, party: EvidenceParty): string {
  if (!check.document) {
    return "no document";
  }
  const type = documentTypeLabel(check.document.type);
  if (check.document.removed) {
    return `${type} (removed)`;
  }
  const held = party.documents.find((item) => item.id === check.document?.id);
  const country = held?.issuingCountryName ?? check.document.issuingCountry;
  return country ? `${type}, ${country}` : type;
}

function statusLine(check: IdentityCheck): string {
  if (check.cancelled) {
    return `Cancelled by ${check.cancelled.by.name} on ${formatInstant(check.cancelled.at)}`;
  }
  if (check.status === "Answered" && check.answeredAt) {
    return `Answered ${formatInstant(check.answeredAt)}${check.reference ? `, reference ${check.reference}` : ""}`;
  }
  return checkStatusLabel(check.status);
}

/** The lines under the row of a check (adviser-portal-due-diligence-identity-checks "Identity checks"). */
function CheckLines({ check }: { check: IdentityCheck }) {
  const lines: ReactNode[] = [];
  if (check.status === "Answered") {
    if (check.results.length === 0) {
      lines.push(<span key="none" className="block">No source had anything to say.</span>);
    }
    check.results.forEach((result, index) => {
      lines.push(
        <span key={`result-${index}`} className="block">
          <span className="block">
            {`${result.source}: name ${resultWord(result.name)}, date of birth ${resultWord(result.dateOfBirth)}, document ${resultWord(result.document)}`}
          </span>
          {result.detail ? <span className="block text-xs text-muted-foreground">{result.detail}</span> : null}
        </span>,
      );
    });
  }
  if (check.status === "Pending" && check.attempts > 0 && check.lastFailure && check.lastAttemptAt) {
    lines.push(
      <span key="failure" className="block">
        {`Tried ${times(check.attempts)}, last on ${formatInstant(check.lastAttemptAt)}: ${failureLabel(check.lastFailure)}. The platform tries again by itself.`}
      </span>,
    );
  }
  if (check.cancelled && check.attempts > 0) {
    lines.push(
      <span key="cancelled" className="block">
        {`It was tried ${times(check.attempts)} before it was cancelled. The provider may hold the details.`}
      </span>,
    );
  }
  if (!check.matchesParticulars) {
    lines.push(
      <span key="stale" className="block">
        For a name or a date of birth that was changed since. A verification cannot rest on it.
      </span>,
    );
  }
  if (check.inEvidence) {
    lines.push(
      <span key="evidence" className="block">
        A verification rests on this check.
      </span>,
    );
  }
  lines.push(
    <span key="consent" className="block text-muted-foreground">
      {`Consent: ${check.consent.how}, given on ${check.consent.givenOn}.`}
    </span>,
  );
  return <div className="flex flex-col gap-1 text-sm">{lines}</div>;
}

/**
 * adviser-portal-due-diligence-identity-checks "Identity checks, in the evidence of a person": a table of the checks of
 * a party of the kind `Person`, oldest first as the read gives them. `actions` draws the button over the table, and
 * `rowAction` the last cell of a row.
 */
export function IdentityChecksSection({
  party,
  actions,
  rowAction,
}: {
  party: EvidenceParty;
  actions?: ReactNode;
  rowAction?: (check: IdentityCheck) => ReactNode;
}) {
  const checks = party.identityChecks ?? [];
  return (
    <Section title="Identity checks" actions={actions}>
      <Muted>{resultIsNotVerification}</Muted>
      {checks.length === 0 ? (
        <Muted>No identity check.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Asked</TableHead>
                  <TableHead>Checked</TableHead>
                  <TableHead>Sent to</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>
                    <span className="sr-only">Actions</span>
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {checks.flatMap((check) => [
                  <TableRow key={check.id}>
                    <TableCell>
                      <span className="block">{formatInstant(check.requestedAt)}</span>
                      <span className="block text-xs text-muted-foreground">{check.requestedBy.name}</span>
                    </TableCell>
                    <TableCell className="min-w-56 whitespace-normal">
                      <span className="block">{`${legalName(check.checked)}, born ${check.checked.dateOfBirth}`}</span>
                      <span className="block text-xs text-muted-foreground">{documentLine(check, party)}</span>
                    </TableCell>
                    <TableCell className="min-w-48 whitespace-normal">{`${check.connection}, which holds it in ${check.countryName}`}</TableCell>
                    <TableCell className="min-w-48 whitespace-normal">{statusLine(check)}</TableCell>
                    <TableCell>{rowAction ? rowAction(check) : null}</TableCell>
                  </TableRow>,
                  <TableRow key={`${check.id}-lines`}>
                    <TableCell colSpan={5} className="whitespace-normal">
                      <CheckLines check={check} />
                    </TableCell>
                  </TableRow>,
                ])}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
    </Section>
  );
}

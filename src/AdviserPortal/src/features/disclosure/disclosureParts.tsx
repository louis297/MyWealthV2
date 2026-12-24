import type { ReactNode } from "react";
import { Muted } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Prose } from "@/features/advice/adviceParts";
import type { FeeRates, StatementSection, StatementVersion } from "@/features/disclosure/disclosureApi";
import { byStage, sectionLabel, stageLabel } from "@/features/disclosure/disclosureLabels";
import { formatAmount } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";

export const versionIsOver = "This version is no longer the current one. The disclosure lines that name it still read by it.";

/** The advisory fee rates of one day, a table for each currency. */
export function FeeRatesTables({ schedules }: { schedules: FeeRates[] }) {
  return schedules.map((schedule) => {
    const name = `${schedule.currency}, from ${schedule.effectiveFrom}`;
    return (
      <div key={schedule.currency} className="flex max-w-xs flex-col gap-1">
        <p className="text-sm">{name}</p>
        <Table aria-label={name}>
          <TableHeader>
            <TableRow>
              <TableHead numeric>From</TableHead>
              <TableHead numeric>Rate a year</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {schedule.bands.map((band) => (
              <TableRow key={band.from}>
                <TableCell numeric>{formatAmount(band.from)}</TableCell>
                <TableCell numeric>{`${band.ratePercent}%`}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
    );
  });
}

/** When a version was written and what it changed. */
export function VersionLines({ version }: { version: StatementVersion }) {
  return (
    <div className="flex flex-col gap-1 text-sm">
      <p>{`Version ${version.version}, written ${formatInstant(version.writtenAt ?? "")}`}</p>
      {version.changeNote ? (
        <p className="max-w-prose break-words whitespace-pre-line">{`What this version changed: ${version.changeNote}`}</p>
      ) : null}
    </div>
  );
}

/**
 * The seven sections under the headings of their stages. `under` draws what a page adds under the text of a section, and
 * `marks` says of a version read on its own which sections it changed.
 */
export function StatementSections({
  version,
  marks,
  under,
}: {
  version: StatementVersion;
  marks?: boolean;
  under?: (section: StatementSection) => ReactNode;
}) {
  return byStage(version.sections).map(({ stage, entries }) => (
    <section key={stage} className="flex flex-col gap-3">
      <h2 className="text-sm font-semibold">{stageLabel(stage)}</h2>
      <Card>
        <CardContent className="flex flex-col gap-6">
          {entries.map((section) => (
            <div key={section.section} data-section={section.section} className="flex flex-col gap-2">
              <h3 className="text-sm font-medium">{sectionLabel(section.section)}</h3>
              {section.text === null ? (
                <Muted>No text. Your firm states nothing here.</Muted>
              ) : (
                <>
                  <Prose>{section.text}</Prose>
                  <p className="text-xs text-muted-foreground">{`Last changed materially in version ${section.changedIn}`}</p>
                  {marks && section.changedIn === version.version ? (
                    <p className="text-xs text-muted-foreground">Changed materially in this version</p>
                  ) : null}
                </>
              )}
              {under?.(section)}
            </div>
          ))}
        </CardContent>
      </Card>
    </section>
  ));
}

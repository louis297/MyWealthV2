import { useState } from "react";
import { Muted, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type CurrentRelease,
  type FundUpdateQuarter,
  useReleaseFundUpdateMutation,
  useWithdrawFundUpdateMutation,
} from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { missingWords, printsNotStated, stateOfRelease } from "@/features/fundUpdates/fundUpdateText";
import { TableCard } from "@/features/fundUpdates/QuarterEndReturns";
import { notAvailable, useDocumentDownload, useReleasedDownload } from "@/features/fundUpdates/releasedFundUpdate";
import { type DialogField, FundDialog } from "@/features/managedFunds/FundDialog";
import { formatInstant } from "@/shared/time/instant";

/** A document that is to be released, and the release that it replaces when one was current as the dialog opened. */
export type Releasing = { executionId: string; replaced: CurrentRelease | undefined };

/** The words of the action on a document, by whether a release is current. */
export const releaseAction = (replaced: CurrentRelease | undefined) => (replaced ? "Release in its place" : "Release");

/** UP19: asks once before a document is released, and says who will read it. The write reads the page again, also after a refusal. */
export function ReleaseDialog({ releasing, quarter, onClose }: { releasing: Releasing; quarter: FundUpdateQuarter; onClose: () => void }) {
  const { fund } = useFundUpdatesPage();
  const [release] = useReleaseFundUpdateMutation();
  const { executionId, replaced } = releasing;
  const { quarterEnd } = quarter;
  const missing = quarter.ready ? quarter.missing : [];
  const question = `Release this document as the fund update of the quarter to ${quarterEnd}?`;
  return (
    <FundDialog
      title={replaced ? "Replace the released fund update?" : question}
      sentences={[
        ...(replaced ? [question] : []),
        "Every adviser and every customer of your firm who is signed in can then read and download it, also one who holds no unit of the fund. The platform sends nothing and tells nobody. Making it public is your firm's step, outside the platform.",
        ...(replaced ? [`The document released on ${formatInstant(replaced.releasedAt)} is kept in the history and is no longer read by others.`] : []),
      ]}
      action={releaseAction(replaced)}
      send={() => release({ fundId: fund.id, quarterEnd, executionId }).unwrap()}
      onClose={onClose}
    >
      {missing.length > 0 ? (
        <div className="flex flex-col gap-1 text-sm">
          <p>{printsNotStated}</p>
          <ul className="flex list-disc flex-col gap-1 pl-5">
            {missing.map((code) => <li key={code}>{missingWords(code, quarterEnd)}</li>)}
          </ul>
        </div>
      ) : null}
    </FundDialog>
  );
}

const reasonField: DialogField = { name: "Reason", label: "Reason", kind: "text", missing: "Enter a reason.", maxLength: 500 };

/** adviser-portal-fund-update "Release" (UP20, UP21): the document that others read, as they read it, for both roles. */
export function FundUpdateRelease({ quarter, onRefused }: { quarter: FundUpdateQuarter; onRefused: () => void }) {
  const { fund, mayWrite } = useFundUpdatesPage();
  const { refused, download } = useReleasedDownload(onRefused);
  const [withdraw] = useWithdrawFundUpdateMutation();
  const [withdrawing, setWithdrawing] = useState(false);
  const { quarterEnd } = quarter;
  const current = quarter.releases.find((release) => release.current);
  return (
    <Section title="Release">
      {current ? (
        <>
          <p className="text-sm">
            {`Released by ${current.releasedBy.name}, ${formatInstant(current.releasedAt)}. Advisers and customers of your firm read this document.`}
          </p>
          <div className="flex flex-wrap gap-2">
            <Button
              type="button" size="sm" variant="outline"
              onClick={() => void download({ managedFundId: fund.id, symbol: fund.unit?.symbol ?? null }, quarterEnd)}
            >
              Download the released document
            </Button>
            {mayWrite ? <Button type="button" size="sm" variant="outline" onClick={() => setWithdrawing(true)}>Withdraw</Button> : null}
          </div>
        </>
      ) : <Muted>No fund update of this quarter is released. Advisers and customers read none.</Muted>}
      {refused ? <p className="text-sm">{notAvailable}</p> : null}
      {withdrawing ? (
        <FundDialog
          title={`Withdraw the fund update of the quarter to ${quarterEnd}?`}
          sentences={[
            "Advisers and customers no longer read a fund update of this quarter. The release is kept in the history with your reason. The platform tells nobody.",
          ]}
          fields={[reasonField]}
          action="Withdraw"
          send={({ Reason }) => withdraw({ fundId: fund.id, quarterEnd, reason: Reason }).unwrap()}
          onClose={() => setWithdrawing(false)}
        />
      ) : null}
    </Section>
  );
}

/** adviser-portal-fund-update "History of the releases" (UP21), the newest first. */
export function FundUpdateHistory({ quarter: { releases } }: { quarter: FundUpdateQuarter }) {
  const { mayWrite } = useFundUpdatesPage();
  const { refused, download } = useDocumentDownload();
  return (
    <Section title="History of the releases">
      {refused ? <p className="text-sm">{notAvailable}</p> : null}
      {releases.length === 0 ? <Muted>Nothing was released for this quarter end.</Muted> : (
        <TableCard>
          <Table aria-label="History of the releases">
            <TableHeader>
              <TableRow>
                <TableHead>Released</TableHead>
                <TableHead>By</TableHead>
                <TableHead>State</TableHead>
                {mayWrite ? <TableHead /> : null}
              </TableRow>
            </TableHeader>
            <TableBody>
              {releases.map((release) => (
                <TableRow key={release.id}>
                  <TableCell>{formatInstant(release.releasedAt)}</TableCell>
                  <TableCell className="min-w-28 whitespace-normal">{release.releasedBy.name}</TableCell>
                  <TableCell className="break-words whitespace-pre-line">
                    {stateOfRelease(release)}
                    {release.withdrawn ? ` by ${release.withdrawn.by.name}: ${release.withdrawn.reason}` : null}
                  </TableCell>
                  {mayWrite ? (
                    <TableCell>
                      <Button type="button" size="sm" variant="outline" onClick={() => void download(release.executionId)}>Download</Button>
                    </TableCell>
                  ) : null}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableCard>
      )}
      <Muted>A release is never changed otherwise and never deleted.</Muted>
    </Section>
  );
}

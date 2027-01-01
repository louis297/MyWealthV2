import { useState } from "react";
import { Link } from "react-router";
import { useAppDispatch } from "@/app/hooks";
import { Messages, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { type FileCall, saveThroughBrowser } from "@/features/dueDiligence/documentFiles";
import { problemsOf } from "@/features/dueDiligence/problems";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { fileKindWords } from "@/features/fundTax/fundTaxText";
import { type FileRequest, inlandRevenueFileName, makeInlandRevenueFile } from "@/features/fundTax/inlandRevenueFile";
import { api } from "@/shared/api/api";

/** A file as the page that makes it knows it, when its dialog opens. The two counts are of the certificates only. */
export type FileToMake = {
  body: FileRequest;
  periodEnd: string;
  fundIrdNumber: string;
  certificateCount?: number;
  holdersWithoutIrdNumber?: number;
};

/** What stands in the place of a button while the fund has no IRD number (point 4). */
export function SetIrdNumberFirst() {
  const { base } = useFundTaxPage();
  return (
    <p className="text-sm">
      {"Set the IRD number of the fund first. "}
      <Link to={base} className={recordLinkClass}>Overview</Link>
    </p>
  );
}

function messagesOf(answer: Extract<FileCall<never>, { ok: false }>): string[] {
  switch (answer.status) {
    case 400:
      return problemsOf({ status: 400, data: { errors: answer.errors, detail: answer.detail } }).general;
    case 403:
      return ["Only an administrator of the firm makes a file."];
    case 404:
      return ["The quarter was not found."];
    default:
      return ["The file could not be made."];
  }
}

type Outcome = { state: "idle" | "making" | "made" } | { state: "refused"; messages: string[] };

/**
 * adviser-portal-fund-tax-statements "Inland Revenue files" (TS11 to TS14): the one dialog of the three files. It has no field: what is
 * made is what the page shows. Each press makes a file and a record of it, so the button is off while a call runs.
 */
export function MakeInlandRevenueFile({ file, onClose }: { file: FileToMake; onClose: () => void }) {
  const { fund } = useFundTaxPage();
  const dispatch = useAppDispatch();
  const [outcome, setOutcome] = useState<Outcome>({ state: "idle" });
  const making = outcome.state === "making";
  const { kind } = file.body;

  async function make() {
    setOutcome({ state: "making" });
    let answer: FileCall<ArrayBuffer>;
    try {
      answer = await makeInlandRevenueFile(fund.id, file.body);
    } catch {
      answer = { ok: false, status: 0, errorKeys: [] };
    }
    if (answer.ok) {
      saveThroughBrowser(answer.value, "text/csv", inlandRevenueFileName(kind, fund.unit?.symbol ?? "", file.periodEnd));
      setOutcome({ state: "made" });
      dispatch(api.util.invalidateTags(["InlandRevenueFile"]));
      return;
    }
    setOutcome({ state: "refused", messages: messagesOf(answer) });
    if (answer.status === 400) {
      // The page showed a button that the server does not take: it is read again, and this message stays.
      dispatch(api.util.invalidateTags(["ManagedFund", "InlandRevenueFile"]));
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next || making ? undefined : onClose())}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{fileKindWords[kind]}</DialogTitle>
        </DialogHeader>
        {outcome.state === "made" ? (
          <p className="text-sm">The file was made and saved. It is in the list of the files made.</p>
        ) : (
          <div className="flex flex-col gap-2 text-sm">
            <p>{`Fund: ${fund.name}`}</p>
            <p>{`IRD number of the fund: ${file.fundIrdNumber}`}</p>
            <p>{`Period end: ${file.periodEnd}`}</p>
            {kind === "InvestorCertificates" ? (
              <p>{`${file.certificateCount} certificates. ${file.holdersWithoutIrdNumber} of them have no IRD number stored and are written with 000000000.`}</p>
            ) : null}
            <p>
              The file is made from the figures of this page, in the layout of Inland Revenue&apos;s file upload specification for a PIE,
              version 1.4 of February 2026.
            </p>
            <p>The platform files nothing with Inland Revenue. A person of the firm takes the file to myIR.</p>
            <p>That you made this file is recorded, with its hash and the time. The record does not say that it was filed.</p>
            {kind === "InvestorCertificates" ? (
              <p>This file holds the IRD number of every unit holder in full. Keep it as the firm keeps tax records.</p>
            ) : null}
            <Messages messages={outcome.state === "refused" ? outcome.messages : []} />
          </div>
        )}
        <DialogFooter>
          {outcome.state === "made" ? (
            <Button type="button" onClick={onClose}>Done</Button>
          ) : (
            <>
              <Button type="button" variant="outline" disabled={making} onClick={onClose}>Cancel</Button>
              <Button type="button" disabled={making} onClick={() => void make()}>Make and save</Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

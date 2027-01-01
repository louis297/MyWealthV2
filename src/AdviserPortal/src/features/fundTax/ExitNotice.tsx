import { useState } from "react";
import { useAppSelector } from "@/app/hooks";
import { Muted } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { type FundTaxQuarter, useMakeExitNoticesMutation } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import type { TradeDocument } from "@/features/reports/reportsApi";
import { TradeDocumentItem } from "@/features/reports/TradeDocuments";
import { isComplianceOfficer, roles } from "@/features/session/roles";

const words = {
  made: "Exit notice made",
  beingMade: "The exit notice is being made.",
  failed: "The exit notice could not be made.",
};

/**
 * adviser-portal-fund-tax-statements TS19, TS20, TS32: the Fund Exit Notice of a tax line, on the page of a quarter and of an Account.
 * The download answers a ComplianceOfficer with 403, so the role reads its state (point 16).
 */
export function ExitNotice({ document }: { document: TradeDocument | null }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return document ? (
    // On a line of its own under the outcome, also when it is words only.
    <div>
      <TradeDocumentItem
        name="Exit notice" document={document} tenantAdmin={role === roles.tenantAdmin} mayDownload={!isComplianceOfficer(role)} words={words}
      />
    </div>
  ) : null;
}

/**
 * adviser-portal-fund-tax-statements TS21, over the lines of an applied quarter that a unit holder left. `allowed` has the action on
 * every applied quarter, for every role (point 15).
 */
export function ExitNoticesOfQuarter({ quarter }: { quarter: FundTaxQuarter }) {
  const { fund, mayWrite } = useFundTaxPage();
  const [make] = useMakeExitNoticesMutation();
  const [isAsking, setIsAsking] = useState(false);
  const [asked, setAsked] = useState(false);
  return (
    <div className="flex flex-col gap-2">
      <Muted>
        A Fund Exit Notice is made for a unit holder who left when the quarter is applied. It is on the line, and in no list of reports. The
        platform stores it and sends it to nobody.
      </Muted>
      {mayWrite && quarter.allowed.includes("MakeExitNotices") ? (
        <div>
          <Button type="button" size="sm" variant="outline" onClick={() => setIsAsking(true)}>Make exit notices</Button>
        </div>
      ) : null}
      {asked ? (
        <p className="text-sm">
          Asked for. A notice shows on its line when it is made. None is made while the Fund Exit Notice is not granted to the firm.
        </p>
      ) : null}
      {isAsking ? (
        <FundDialog
          title="Make exit notices?"
          sentences={[
            "A Fund Exit Notice is made for each line of a unit holder who left that has no notice, or whose notice failed. A line that has one gets no second one. The platform stores the notices and sends none.",
          ]}
          action="Make exit notices"
          send={() => make({ fundId: fund.id, quarterId: quarter.id }).unwrap()}
          onDone={() => setAsked(true)}
          onClose={() => setIsAsking(false)}
        />
      ) : null}
    </div>
  );
}

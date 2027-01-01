import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { isNotFound, isRefusal } from "@/features/dueDiligence/problems";
import { FundUpdateDocuments } from "@/features/fundUpdates/FundUpdateDocuments";
import { type FundUpdateQuarter, useGetFundUpdateQuarterQuery } from "@/features/fundUpdates/fundUpdatesApi";
import { FundUpdateHistory, FundUpdateRelease } from "@/features/fundUpdates/FundUpdateRelease";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { missingWords, notReadyWords, printsNotStated, readyWords } from "@/features/fundUpdates/fundUpdateText";
import { QuarterEndAssets } from "@/features/fundUpdates/QuarterEndAssets";
import { QuarterEndReturns } from "@/features/fundUpdates/QuarterEndReturns";

function Head({ quarter }: { quarter: FundUpdateQuarter }) {
  return (
    <Section title={`Quarter to ${quarter.quarterEnd}`}>
      <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
        <span>{readyWords(quarter.ready)}</span>
        {quarter.releases.some((release) => release.current) ? <span>Released</span> : null}
      </p>
      {quarter.ready ? null : (
        <div className="flex flex-col gap-1 text-sm">
          <p>{notReadyWords[quarter.notReady] ?? quarter.notReady}</p>
          <Muted>The figures can be read and the document made once it is ready.</Muted>
        </div>
      )}
    </Section>
  );
}

/** UP11: what a document made now prints as "Not stated", each with the tab on which it is written. */
function Missing({ missing, quarterEnd }: { missing: string[]; quarterEnd: string }) {
  const { base } = useFundUpdatesPage();
  return (
    <Section title="What the document would lack">
      <div className="flex flex-col gap-2 text-sm">
        <p>{printsNotStated}</p>
        <ul className="flex list-disc flex-col gap-1 pl-5">
          {missing.map((code) => (
            <li key={code}>
              <Link to={`${base}/${code === "TargetMix" ? "target-mix" : "texts"}`} className={recordLinkClass}>{missingWords(code, quarterEnd)}</Link>
            </li>
          ))}
        </ul>
        <Muted>Nothing stops the document or its release.</Muted>
      </div>
    </Section>
  );
}

/** adviser-portal-fund-update "The page of a quarter end" (UP10 to UP21), in the order of the document. */
export function QuarterEndPage() {
  const { quarterEnd = "" } = useParams();
  const { fund, base, mayWrite } = useFundUpdatesPage();
  const { currentData: quarter, error, refetch } = useGetFundUpdateQuarterQuery({ fundId: fund.id, quarterEnd }, { refetchOnMountOrArgChange: true });

  // A 404 is a day that is no quarter end, and a 400 a path that is no date.
  if (isNotFound(error) || isRefusal(error)) {
    return (
      <div className="flex flex-col gap-1 text-sm">
        <Muted>This day is no quarter end of the fund, or it has not come.</Muted>
        <p>
          <Link to={base} className={recordLinkClass}>All quarter ends</Link>
        </p>
      </div>
    );
  }
  if (!quarter) {
    return <Muted>{error ? "The quarter end could not be read." : "Loading…"}</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <Head quarter={quarter} />
      {quarter.ready ? (
        <>
          {quarter.missing.length > 0 ? <Missing missing={quarter.missing} quarterEnd={quarter.quarterEnd} /> : null}
          <Muted>Worked out now, from what the platform stored. A document prints these figures as they are when it is made.</Muted>
          <QuarterEndReturns figures={quarter} quarterEnd={quarter.quarterEnd} />
          <QuarterEndAssets figures={quarter} quarterEnd={quarter.quarterEnd} />
        </>
      ) : null}
      {mayWrite ? <FundUpdateDocuments key={`document-${quarter.quarterEnd}`} quarter={quarter} /> : null}
      <FundUpdateRelease key={`release-${quarter.quarterEnd}`} quarter={quarter} onRefused={() => void refetch()} />
      <FundUpdateHistory key={`history-${quarter.quarterEnd}`} quarter={quarter} />
    </div>
  );
}

import { type ReactNode, useState } from "react";
import { Link, useParams } from "react-router";
import { Muted, Page, PageHeading, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type AdvisedPortfolio,
  type MyAdviceRecord,
  type MyDecision,
  type MyRecommendation,
  type RecordRef,
  useGetMyAdviceRecordQuery,
} from "@/features/advice/adviceApi";
import {
  actionLabel,
  assetCategoryLabel,
  channelLabel,
  matchSentence,
  noProfileSentence,
  outcomeSentence,
  shareText,
} from "@/features/advice/adviceLabels";
import { adviceLinkClass, Fold, NoAnswer, Part, Prose } from "@/features/advice/adviceParts";
import { MyProjections } from "@/features/advice/MyProjections";
import { downloadAdviceDocument } from "@/features/reports/reportDownload";

function RecordLink({ record }: { record: RecordRef }) {
  return (
    <Link to={`/advice/records/${record.id}`} className={adviceLinkClass}>
      {record.title}
    </Link>
  );
}

function Block({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Section title={title}>
      <Card>
        <CardContent className="flex flex-col gap-4">{children}</CardContent>
      </Card>
    </Section>
  );
}

function ShareTable({ label, head, rows }: { label: string; head: string; rows: { key: string; name: string; share: number }[] }) {
  return (
    <Table aria-label={label}>
      <TableHeader>
        <TableRow>
          <TableHead>{head}</TableHead>
          <TableHead numeric>Share</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {rows.map((row) => (
          <TableRow key={row.key}>
            <TableCell className="whitespace-normal">{row.name}</TableCell>
            <TableCell numeric>{shareText(row.share)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

/** C117: the portfolio from the record. The page reads no portfolio of today. */
function PortfolioThen({ portfolio }: { portfolio: AdvisedPortfolio }) {
  const { categories, notCategorised } = portfolio.assetMix;
  return (
    <div className="flex flex-col gap-3">
      <Muted>Portfolios change over time. This is how it was on the day of the advice.</Muted>
      {portfolio.description ? <Prose>{portfolio.description}</Prose> : null}
      {portfolio.objective ? <Prose>{portfolio.objective}</Prose> : null}
      <ShareTable
        label="Investments"
        head="Investment"
        rows={portfolio.lines.map((line) => ({ key: line.instrumentId, name: `${line.name} (${line.symbol})`, share: line.targetWeight }))}
      />
      <ShareTable
        label="Kinds of asset"
        head="Kind of asset"
        rows={[
          ...categories.map((row) => ({ key: row.category, name: assetCategoryLabel(row.category), share: row.share })),
          ...(notCategorised > 0 ? [{ key: "none", name: "No kind recorded", share: notCategorised }] : []),
        ]}
      />
    </div>
  );
}

function Text({ title, text }: { title: string; text: string | null }) {
  return text ? (
    <Part title={title}>
      <Prose>{text}</Prose>
    </Part>
  ) : null;
}

/** The matches for which the firm writes a reason. */
function asksForReason(profileMatch: string | null) {
  return profileMatch === "NotNamed" || profileMatch === "NotStated";
}

/** C116: one recommendation, in the words of the page. */
function Recommendation({ recommendation, profile }: { recommendation: MyRecommendation; profile: string | null }) {
  const { account, action, portfolio, heldPortfolio, profileMatch, departureReason } = recommendation;
  const goals = recommendation.goals.map((goal) => goal.name).filter((name) => name !== null);
  const portfolioName = portfolio?.name ?? heldPortfolio?.name;
  return (
    <Card>
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-col gap-1 text-sm">
          <h3 className="font-medium break-words">
            {account ? (
              <Link to={`/accounts/${account.id}`} className={adviceLinkClass}>
                {account.name}
              </Link>
            ) : (
              "A new account"
            )}
          </h3>
          <p className="break-words">{`${actionLabel(action)}${portfolioName ? `: ${portfolioName}` : ""}`}</p>
          {profileMatch ? <p>{matchSentence(profileMatch, profile)}</p> : null}
          {asksForReason(profileMatch) && departureReason ? <Prose>{`Your adviser's reason: ${departureReason}`}</Prose> : null}
        </div>
        <Text title="Why" text={recommendation.reasons} />
        <Text title="What it may bring" text={recommendation.benefits} />
        <Text title="What can go wrong" text={recommendation.risks} />
        <Text title="What else was considered" text={recommendation.alternatives} />
        <Text title="What the change means" text={recommendation.whatChanges} />
        {goals.length > 0 ? <p className="text-sm">{`For your goals: ${goals.join(", ")}`}</p> : null}
        {portfolio ? (
          <Fold label="The portfolio as it was recommended to you">
            <PortfolioThen portfolio={portfolio} />
          </Fold>
        ) : null}
      </CardContent>
    </Card>
  );
}

function BasedOn({ record }: { record: MyAdviceRecord }) {
  const { factFind, riskProfile } = record;
  return (
    <Block title="What it was based on">
      {factFind ? (
        <p className="text-sm">
          <Link to={`/advice/fact-find/${factFind.version}`} className={adviceLinkClass}>
            What you had told us then
          </Link>
        </p>
      ) : (
        <p className="text-sm">No record of your situation was used.</p>
      )}
      {riskProfile ? (
        <div className="flex flex-col gap-1">
          <p className="text-sm">{`Your risk profile then: ${riskProfile.profile}`}</p>
          {riskProfile.profileDescription ? <Prose>{riskProfile.profileDescription}</Prose> : null}
        </div>
      ) : (
        <p className="text-sm">{noProfileSentence}</p>
      )}
    </Block>
  );
}

function Decision({ decision }: { decision: MyDecision }) {
  return (
    <div className="flex flex-col gap-1 text-sm">
      <p>{outcomeSentence(decision.outcome)}</p>
      <p className="text-muted-foreground">{`On ${decision.decidedOn}, ${channelLabel(decision.channel)}`}</p>
      {decision.note ? <Prose>{decision.note}</Prose> : null}
    </div>
  );
}

function YourDecision({ record }: { record: MyAdviceRecord }) {
  // The decision is the line recorded last, and the lines come with the latest first (advice-records R33, R37).
  const earlier = record.decisions.slice(1);
  return (
    <Block title="Your decision">
      {record.decision ? (
        <Decision decision={record.decision} />
      ) : (
        <p className="text-sm">No decision is recorded yet. Tell your adviser what you decide.</p>
      )}
      {earlier.length > 0 ? (
        <Part title="Earlier entries">
          {earlier.map((decision) => (
            <Decision key={decision.recordedAt} decision={decision} />
          ))}
        </Part>
      ) : null}
    </Block>
  );
}

/** C125: the advice as a file, once it is made. */
function DocumentLink({ recordId }: { recordId: string }) {
  const [unavailable, setUnavailable] = useState(false);
  return (
    <p className="text-sm">
      <button
        type="button"
        className={adviceLinkClass}
        onClick={() => void downloadAdviceDocument(recordId).then((sent) => setUnavailable(!sent))}
      >
        Download this advice (PDF)
      </button>
      {unavailable ? <span className="block text-muted-foreground">Download not available.</span> : null}
    </p>
  );
}

/** customer-portal-advice C115 to C118, C126: one piece of advice as it was given, read only. */
export function AdviceRecordPage() {
  const { recordId = "" } = useParams();
  const { data: record, error } = useGetMyAdviceRecordQuery(recordId);

  if (!record || error) {
    return <NoAnswer error={error} />;
  }

  const { given, scope, replacedBy, replaces } = record;
  return (
    <Page>
      <PageHeading
        title={record.title}
        description={
          given
            ? `Given to you on ${given.on}, ${channelLabel(given.channel)}, by ${given.by}. Your adviser then: ${given.adviser}.`
            : undefined
        }
      />
      {replacedBy ? (
        <p className="text-sm">
          This advice was replaced by <RecordLink record={replacedBy} />
          {` of ${replacedBy.givenOn}.`}
        </p>
      ) : null}
      {replaces ? (
        <p className="text-sm">
          This advice replaced <RecordLink record={replaces} />
          {` of ${replaces.givenOn}.`}
        </p>
      ) : null}
      {record.document ? <DocumentLink recordId={record.id} /> : null}
      <Block title="What the advice covers">
        {scope?.text ? <Prose>{scope.text}</Prose> : null}
        <Text title="What it does not cover" text={scope?.limits ?? null} />
        {scope?.explainedOn ? <p className="text-xs text-muted-foreground">{`Explained to you on ${scope.explainedOn}`}</p> : null}
      </Block>
      <BasedOn record={record} />
      {record.recommendations.length > 0 ? (
        <Section title="What your adviser recommended">
          {record.recommendations.map((recommendation) => (
            <Recommendation key={recommendation.id} recommendation={recommendation} profile={record.riskProfile?.profile ?? null} />
          ))}
        </Section>
      ) : null}
      <MyProjections projections={record.projections} />
      {record.otherAdvice ? (
        <Block title="Other advice">
          <Prose>{record.otherAdvice}</Prose>
        </Block>
      ) : null}
      {record.changeFromEarlier ? (
        <Block title="What changed from the earlier advice">
          <Prose>{record.changeFromEarlier}</Prose>
        </Block>
      ) : null}
      <YourDecision record={record} />
      <Muted>
        This is a record of what your adviser told you. If it is not what you were told, tell your adviser or the firm.
      </Muted>
    </Page>
  );
}

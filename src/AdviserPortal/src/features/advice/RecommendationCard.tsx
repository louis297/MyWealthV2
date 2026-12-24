import type { ReactNode } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { actionLabel, gapLabel, matchSentence, newAccount } from "@/features/advice/adviceRecordLabels";
import type { AdvicePortfolio, Recommendation } from "@/features/advice/adviceRecordsApi";
import { Prose } from "@/features/advice/adviceParts";
import { Fold } from "@/features/advice/Fold";
import { assetCategoryLabel, assetCategoryText, notCategorised, shareText } from "@/features/portfolios/assetCategories";
import { PurposeStated } from "@/features/portfolios/PortfolioPurposeSections";
import type { AssetMix } from "@/features/portfolios/portfoliosApi";
import { isComplianceOfficer } from "@/features/session/roles";

export function recommendationName(recommendation: Pick<Recommendation, "account">) {
  return recommendation.account?.name ?? newAccount;
}

/** A label over a text of the record. */
export function Labelled({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-1">
      <p className="text-xs text-muted-foreground">{label}</p>
      {children}
    </div>
  );
}

function Lines({ lines }: { lines: AdvicePortfolio["lines"] }) {
  return (
    <Table aria-label="Target lines">
      <TableHeader>
        <TableRow>
          <TableHead>Instrument</TableHead>
          <TableHead numeric>Weight</TableHead>
          <TableHead>Asset category</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {lines.map((line) => (
          <TableRow key={line.instrumentId}>
            <TableCell className="whitespace-normal">{`${line.symbol} — ${line.name}`}</TableCell>
            <TableCell numeric>{line.targetWeight}</TableCell>
            <TableCell>{assetCategoryText(line.assetCategories)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

function Mix({ mix }: { mix: AssetMix }) {
  return (
    <>
      <Table aria-label="Asset mix">
        <TableHeader>
          <TableRow>
            <TableHead>Category</TableHead>
            <TableHead numeric>Share</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {mix.categories.map((row) => (
            <TableRow key={row.category}>
              <TableCell>{assetCategoryLabel(row.category)}</TableCell>
              <TableCell numeric>{shareText(row.share)}</TableCell>
            </TableRow>
          ))}
          {mix.notCategorised > 0 ? (
            <TableRow>
              <TableCell>{notCategorised}</TableCell>
              <TableCell numeric>{shareText(mix.notCategorised)}</TableCell>
            </TableRow>
          ) : null}
        </TableBody>
      </Table>
      <p className="text-sm">
        {mix.growthShare === null
          ? "Growth assets: not known. Some instruments have no asset category."
          : `Growth assets: ${shareText(mix.growthShare)}%`}
      </p>
    </>
  );
}

/** AR6: the portfolio as the read gives it: that of today while a person writes, the kept one once the advice was given. */
function PortfolioAsRead({ portfolio, given }: { portfolio: AdvicePortfolio; given: boolean }) {
  // adviser-portal-compliance-officer-accounts CR1: the role cannot open a portfolio, so it gets no link to one.
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  return (
    <div className="flex flex-col gap-3">
      {given ? (
        <Muted>
          As it was when the advice was given.{" "}
          {officer ? null : (
            <Link to={`/portfolios/${portfolio.id}`} className={recordLinkClass}>
              The portfolio today
            </Link>
          )}
        </Muted>
      ) : null}
      <Labelled label="Description">
        <Prose>{portfolio.description ?? "Not stated"}</Prose>
      </Labelled>
      <Labelled label="Investment objective">
        <Prose>{portfolio.objective ?? "Not stated"}</Prose>
      </Labelled>
      <p className="text-sm">
        {portfolio.suitedProfiles.length > 0
          ? `Your firm states it for: ${portfolio.suitedProfiles
              .map((profile) => (profile.onList ? profile.name : `${profile.name} (no longer on the firm's list)`))
              .join(", ")}`
          : "Your firm states no risk profile for it."}
      </p>
      <PurposeStated portfolio={portfolio} />
      <Lines lines={portfolio.lines} />
      <Mix mix={portfolio.assetMix} />
    </div>
  );
}

/** A text of the recommendation under its label. One that is empty shows its gap when it is asked for, else nothing. */
function Text({ label, text, gap, missing }: { label: string; text: string | null; gap?: string; missing: string[] }) {
  if (text) {
    return (
      <Labelled label={label}>
        <Prose>{text}</Prose>
      </Labelled>
    );
  }
  return gap && missing.includes(gap) ? (
    <Labelled label={label}>
      <Muted>{`Still missing: ${gapLabel(gap)}.`}</Muted>
    </Labelled>
  ) : null;
}

/**
 * adviser-portal-advice-records "A card of a recommendation" (AR5, AR6). A profile match is plain text, a departure too:
 * it compares two names of the firm and says nothing about the advice.
 */
export function RecommendationCard({
  recommendation,
  profile,
  given,
}: {
  recommendation: Recommendation;
  /** The risk profile the record rests on. */
  profile: string | null;
  given: boolean;
}) {
  const { portfolio, heldPortfolio, goals, profileMatch, missing } = recommendation;
  const goalNames = goals.map((goal) => goal.name).filter((name) => name !== null);
  return (
    <Card>
      <CardContent className="flex flex-col gap-3">
        <div className="flex flex-col gap-1">
          <h4 className="text-sm font-medium break-words">{recommendationName(recommendation)}</h4>
          <p className="text-sm break-words">
            {`${actionLabel(recommendation.action)}${portfolio ? `: ${portfolio.name}` : ""}`}
          </p>
        </div>
        {heldPortfolio && recommendation.action !== "Assign" ? (
          <p className="text-sm">{`The account follows ${heldPortfolio.name}.`}</p>
        ) : null}
        {profileMatch ? <p className="text-sm">{matchSentence(profileMatch, profile)}</p> : null}
        <Text
          label={profileMatch === "NotStated" ? "Why this portfolio, with no risk profile stated" : "Why it is a departure"}
          text={recommendation.departureReason}
          gap="DepartureReason"
          missing={missing}
        />
        {portfolio ? (
          <Fold label="The portfolio">
            <PortfolioAsRead portfolio={portfolio} given={given} />
          </Fold>
        ) : null}
        {goalNames.length > 0 ? <p className="text-sm">{`Serves the goals: ${goalNames.join(", ")}.`}</p> : null}
        <Text label="Why" text={recommendation.reasons} gap="Reasons" missing={missing} />
        <Text label="What it may bring" text={recommendation.benefits} missing={missing} />
        <Text label="What can go wrong" text={recommendation.risks} gap="Risks" missing={missing} />
        <Text label="What else was considered" text={recommendation.alternatives} missing={missing} />
        <Text label="What the change means" text={recommendation.whatChanges} gap="WhatChanges" missing={missing} />
      </CardContent>
    </Card>
  );
}

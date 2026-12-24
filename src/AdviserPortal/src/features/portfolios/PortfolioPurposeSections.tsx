import type { ReactNode } from "react";
import { Link } from "react-router";
import { Muted, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { assetCategoryLabel, notCategorised, shareText } from "@/features/portfolios/assetCategories";
import type { AssetMix, Portfolio } from "@/features/portfolios/portfoliosApi";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** A statement in the firm's words: its lines are kept, and it breaks between words. */
function Statement({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="space-y-1">
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="max-w-prose text-sm break-words whitespace-pre-line">{children ?? "Not stated"}</dd>
    </div>
  );
}

/** adviser-portal-portfolios P21: when the purpose was stated and by whom, by the name of that day. Nothing until it was. */
export function PurposeStated({ portfolio }: { portfolio: Pick<Portfolio, "purposeStatedAt" | "purposeStatedBy"> }) {
  const { purposeStatedAt, purposeStatedBy } = portfolio;
  return purposeStatedAt ? (
    <Muted>{`Stated ${formatInstant(purposeStatedAt)}${purposeStatedBy ? ` by ${purposeStatedBy.name}` : ""}`}</Muted>
  ) : null;
}

/** adviser-portal-portfolios P21: what the firm states that the portfolio is for. */
export function PurposeSection({ portfolio }: { portfolio: Portfolio }) {
  const { suitedProfiles } = portfolio;
  return (
    <Section
      title="What it is for"
      actions={
        <Link to={`/portfolios/${portfolio.id}/purpose`} className={cn(buttonVariants({ variant: "outline" }))}>
          Edit what it is for
        </Link>
      }
    >
      <Card>
        <CardContent>
          <dl className="flex flex-col gap-4">
            <Statement label="Description">{portfolio.description}</Statement>
            <Statement label="Investment objective">{portfolio.objective}</Statement>
            <Statement label="Suits risk profiles">
              {suitedProfiles.length === 0
                ? null
                : suitedProfiles
                    .map((profile) => (profile.onList ? profile.name : `${profile.name} (no longer on the firm's list)`))
                    .join(", ")}
            </Statement>
          </dl>
        </CardContent>
      </Card>
      <PurposeStated portfolio={portfolio} />
    </Section>
  );
}

/** adviser-portal-portfolios P22: the asset mix of the target weights, with the growth share. */
export function AssetMixSection({ mix }: { mix: AssetMix }) {
  return (
    <Section title="Asset mix">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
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
        </CardContent>
      </Card>
      <p className="text-sm">
        {mix.growthShare === null
          ? "Growth assets: not known. Some instruments have no asset category."
          : `Growth assets: ${shareText(mix.growthShare)}%`}
      </p>
      <Muted>
        Growth assets are equities and property. The shares are of the target weights, not of what an account holds.
      </Muted>
    </Section>
  );
}

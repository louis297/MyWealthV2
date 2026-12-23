import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { type FactFind, useGetFactFindQuery } from "@/features/advice/adviceApi";
import { statedAmount } from "@/features/advice/adviceLabels";
import { adviceRoute, factFindVersionRoute, Part, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { FactFindParts, MissingLines } from "@/features/advice/FactFindParts";
import { isComplianceOfficer } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** adviser-portal-advice AV5: the net worth the platform holds, beside what the customer said and never added to it. */
function OnThePlatform({ customerId, netWorth }: { customerId: string; netWorth: FactFind["netWorth"] }) {
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  const { folded, asOf } = netWorth;
  return (
    <Part title="On the platform">
      <p className="text-sm">
        {`${statedAmount(folded.total, folded.currency)} at ${formatInstant(asOf)}`}{" "}
        <Link to={officer ? `/customers/${customerId}/accounts` : `/customers/${customerId}`} className={recordLinkClass}>
          Net worth
        </Link>
      </p>
      <Muted>
        What the customer holds in accounts with your firm and in accounts recorded here. Debts are not counted in it, so do
        not add it to the sums above.
      </Muted>
    </Part>
  );
}

/** adviser-portal-advice-records AR2: whether advice, or a review of it, rests on this version, and the earlier ones that are kept. */
function Versions({ customerId, factFind }: { customerId: string; factFind: FactFind }) {
  const earlier = factFind.versions.filter((version) => version.keptAt !== null && version.number !== factFind.version);
  return (
    <>
      {factFind.kept && factFind.version !== null ? (
        <p className="text-sm">{`Advice or a review of advice rests on this version. The next change starts version ${factFind.version + 1}.`}</p>
      ) : null}
      {earlier.length > 0 ? (
        <p className="flex flex-wrap gap-x-3 text-sm">
          Earlier versions:
          {earlier.map((version) => (
            <Link key={version.number} to={factFindVersionRoute(customerId, version.number)} className={recordLinkClass}>
              {`Version ${version.number}`}
            </Link>
          ))}
        </p>
      ) : null}
    </>
  );
}

/** adviser-portal-advice "Fact find" (AV2 to AV5): what the customer told the firm, with the day of each part. */
export function FactFindSection({ customerId }: { customerId: string }) {
  const mayWrite = useMayWriteAdvice();
  const read = useGetFactFindQuery(customerId, { skip: !customerId, refetchOnMountOrArgChange: true });
  const factFind = read.data;

  if (!factFind) {
    return (
      <Section title="Fact find">
        <Muted>{read.isError ? "The fact find could not be read." : "Loading…"}</Muted>
      </Section>
    );
  }

  const form = adviceRoute(customerId, "/fact-find/edit");
  if (factFind.version === null) {
    return (
      <Section title="Fact find">
        <Muted>No fact find yet.</Muted>
        {mayWrite ? (
          <p>
            <Link to={form} className={cn(buttonVariants({ size: "sm" }))}>
              Start the fact find
            </Link>
          </p>
        ) : null}
      </Section>
    );
  }

  return (
    <Section
      title="Fact find"
      actions={
        mayWrite ? (
          <Link to={form} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
            Edit the fact find
          </Link>
        ) : null
      }
    >
      <Card>
        <CardContent className="flex flex-col gap-6">
          <Versions customerId={customerId} factFind={factFind} />
          <MissingLines missing={factFind.missing} />
          <FactFindParts factFind={factFind} />
          <OnThePlatform customerId={customerId} netWorth={factFind.netWorth} />
          {factFind.updatedAt ? (
            <p className="text-xs text-muted-foreground">
              {`Last changed ${formatInstant(factFind.updatedAt)}${factFind.updatedBy ? ` by ${factFind.updatedBy.name}` : ""}`}
            </p>
          ) : null}
        </CardContent>
      </Card>
    </Section>
  );
}

import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { adviceRoute } from "@/features/advice/adviceParts";
import { useGetFactFindVersionQuery } from "@/features/advice/adviceRecordsApi";
import { FactFindParts, MissingLines } from "@/features/advice/FactFindParts";
import { isNotFound } from "@/features/dueDiligence/problems";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-advice-records "The page of a version of a fact find" (AR2): what advice rested on, and no action. */
export function FactFindVersionPage() {
  const { id = "", number = "" } = useParams();
  const read = useGetFactFindVersionQuery({ customerId: id, number }, { refetchOnMountOrArgChange: true });
  const version = read.data;

  if (!version) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The fact find could not be read." : "Loading…"}</Muted>;
  }

  const keptAt = version.versions.find((line) => line.number === version.version)?.keptAt;
  return (
    <Section title={`Fact find, version ${version.version}`}>
      <p className="text-sm">
        {keptAt
          ? `Version ${version.version} of the fact find, kept on ${formatInstant(keptAt)} because advice or a review of advice rests on it. It does not change.`
          : `Version ${version.version} of the fact find. No advice rests on it, and it can still change.`}
      </p>
      <Card>
        <CardContent className="flex flex-col gap-6">
          <MissingLines missing={version.missing} />
          <FactFindParts factFind={version} />
          <p className="text-xs text-muted-foreground">
            {`Last changed ${formatInstant(version.updatedAt)}${version.updatedBy ? ` by ${version.updatedBy.name}` : ""}`}
          </p>
        </CardContent>
      </Card>
      <p className="text-sm">
        <Link to={adviceRoute(id)} className={recordLinkClass}>
          Back to Advice
        </Link>
      </p>
    </Section>
  );
}

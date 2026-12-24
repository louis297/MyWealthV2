import { Link, useParams } from "react-router";
import { Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { AdviserStatementLines } from "@/features/disclosure/AdviserStatementParts";
import { useGetAdviserStatementQuery, useGetAdviserStatementVersionQuery } from "@/features/disclosure/disclosureApi";
import { versionIsOver } from "@/features/disclosure/disclosureParts";
import { isNotFound } from "@/features/dueDiligence/problems";

/** adviser-portal-disclosure "The page of a version" of an adviser statement (DS10). No action. */
export function AdviserStatementVersionPage() {
  const { id = "", number = "" } = useParams();
  const read = useGetAdviserStatementVersionQuery({ adviserId: id, number }, { refetchOnMountOrArgChange: true });
  const current = useGetAdviserStatementQuery({ adviserId: id }, { refetchOnMountOrArgChange: true });
  const version = read.data;

  if (!version) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The version could not be read." : "Loading…"}</Muted>;
  }

  return (
    <Page className="max-w-2xl">
      <PageHeading title={`Version ${version.version} of the statement about ${version.adviser.name}`} />
      {current.data && current.data.version !== version.version ? <p className="text-sm">{versionIsOver}</p> : null}
      <Card>
        <CardContent className="flex flex-col gap-4">
          <AdviserStatementLines statement={version} />
        </CardContent>
      </Card>
      <p className="text-sm">
        <Link to={`/advisers/${id}`} className={recordLinkClass}>
          {version.adviser.name}
        </Link>
      </p>
    </Page>
  );
}

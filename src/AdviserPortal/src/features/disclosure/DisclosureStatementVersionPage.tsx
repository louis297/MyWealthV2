import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { useGetDisclosureStatementQuery, useGetDisclosureStatementVersionQuery } from "@/features/disclosure/disclosureApi";
import { StatementSections, VersionLines, versionIsOver } from "@/features/disclosure/disclosureParts";
import { isNotFound } from "@/features/dueDiligence/problems";

/** adviser-portal-disclosure "The page of a version" (DS5): one version, with no fee schedule and no action. */
export function DisclosureStatementVersionPage() {
  const { number = "" } = useParams();
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId) ?? "";
  const read = useGetDisclosureStatementVersionQuery({ tenantId, number }, { skip: !tenantId, refetchOnMountOrArgChange: true });
  const current = useGetDisclosureStatementQuery({ tenantId }, { skip: !tenantId, refetchOnMountOrArgChange: true });
  const version = read.data;

  if (!version) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The version could not be read." : "Loading…"}</Muted>;
  }

  return (
    <Page>
      <PageHeading title={`Version ${version.version} of your firm's disclosure statement`} />
      {current.data && current.data.version !== version.version ? <p className="text-sm">{versionIsOver}</p> : null}
      <VersionLines version={version} />
      <StatementSections version={version} marks />
      <p className="text-sm">
        <Link to="/disclosure-statement" className={recordLinkClass}>
          Disclosure statement
        </Link>
      </p>
    </Page>
  );
}

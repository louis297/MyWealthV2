import { useParams } from "react-router";
import { Page, PageHeading } from "@/components/portal";
import { useGetMyDisclosureQuery } from "@/features/advice/adviceApi";
import { NoAnswer } from "@/features/advice/adviceParts";

/** customer-portal-disclosure C129: one time the Customer was given something about the firm, read only. */
export function DisclosurePage() {
  const { disclosureId = "" } = useParams();
  const { data, error } = useGetMyDisclosureQuery(disclosureId);
  if (!data || error) {
    return <NoAnswer error={error} />;
  }
  return (
    <Page>
      <PageHeading title={`What you were given on ${data.givenOn}`} />
    </Page>
  );
}

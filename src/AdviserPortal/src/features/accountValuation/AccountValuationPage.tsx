import { Link, useParams } from "react-router";
import { Muted, Page, PageHeading } from "@/components/portal";
import { useGetAccountQuery } from "@/features/accounts/accountsApi";

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** adviser-portal-valuation-of-a-day VD1–VD15: the valuation of one day of an account. */
export function AccountValuationPage() {
  const { id = "" } = useParams();
  const account = useGetAccountQuery(id);

  if (isNotFound(account.error)) {
    return <Muted>Not found</Muted>;
  }

  const data = account.data;

  return (
    <Page>
      <PageHeading
        title="Value on a day"
        description={
          data ? (
            <>
              <Link to={`/accounts/${data.id}`} className="underline underline-offset-4">
                {data.name}
              </Link>{" "}
              <span>{`${data.custodyMode} · ${data.currency}`}</span>
            </>
          ) : null
        }
      />
    </Page>
  );
}

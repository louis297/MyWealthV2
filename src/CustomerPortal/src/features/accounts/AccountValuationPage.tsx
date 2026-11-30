import { Link, useParams } from "react-router";
import { Muted, Page, PageHeading } from "@/components/portal";
import { useGetAccountQuery } from "@/features/accounts/accountsApi";
import { custodyLabel } from "@/features/accounts/custodyLabel";

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** customer-portal C53–C56: the value of one day of an own account. */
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
              <span>{`${custodyLabel(data.custodyMode)} · ${data.currency}`}</span>
            </>
          ) : null
        }
      />
    </Page>
  );
}

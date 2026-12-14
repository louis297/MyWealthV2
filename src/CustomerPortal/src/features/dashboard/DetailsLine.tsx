import { Link } from "react-router";
import { recordLinkClass } from "@/components/portal";
import { useGetAccountCountQuery } from "@/features/accounts/accountsApi";
import { useGetMyDueDiligenceQuery } from "@/features/profile/profileApi";

/**
 * customer-portal-due-diligence C106: for a Customer with no account, and only then, one line that says where to look
 * while the firm has not approved their details. Nothing is shown while a read has not answered or when one fails.
 */
export function DetailsLine() {
  const accounts = useGetAccountCountQuery();
  const noAccount = accounts.data?.totalCount === 0;
  const details = useGetMyDueDiligenceQuery(undefined, { skip: !noAccount });

  if (!noAccount || details.isError || details.data?.status !== "InProgress") {
    return null;
  }
  return (
    <p className="text-sm">
      Your firm is still setting up your details. See what it holds on your{" "}
      <Link to="/profile" className={recordLinkClass}>
        Profile
      </Link>
      .
    </p>
  );
}

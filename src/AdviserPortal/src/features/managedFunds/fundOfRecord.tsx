import { Link } from "react-router";
import { recordLinkClass } from "@/components/portal";

/** managed-funds R33: the fund of a bank, custodian or ledger record. Both are null on a record of the Customers' pool. */
export type FundOfRecord = { managedFundId: string | null; managedFundName: string | null };

/** adviser-portal-managed-funds FU38: under the account of a fund's record, whose account it is. Nothing in the
 * Customers' pool. */
export function FundAccountOf({ kind, record }: { kind: "bank" | "safekeeping"; record: FundOfRecord }) {
  return record.managedFundId ? (
    <span className="block text-muted-foreground text-xs">{`Fund ${kind} account of ${record.managedFundName}`}</span>
  ) : null;
}

/** The name of a fund as a link to its page, where a row of a Customer names its Customer (FU36). Nothing for a record of
 * the Customers' pool. */
export function FundLink({ record }: { record: FundOfRecord }) {
  return record.managedFundId ? (
    <Link to={`/managed-funds/${record.managedFundId}`} className={recordLinkClass}>{record.managedFundName}</Link>
  ) : null;
}

/** FU38: the rows of the Customers' pool first, then each fund's by the name of the fund, each in the order they came. */
export function inPoolOrder<T extends FundOfRecord>(rows: readonly T[]): T[] {
  return [...rows].sort((one, other) => (one.managedFundName ?? "").localeCompare(other.managedFundName ?? ""));
}

/** FU39: whose money or holdings a bank or custodian record is of. */
export const heldFor = (record: FundOfRecord) => record.managedFundName ?? "Customers";

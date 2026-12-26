import type { ReactNode } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass } from "@/components/portal";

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

/** managed-funds R14: whose a row is, a Customer's or a managed fund's. The names of a Customer are null on a row of a
 * fund. The fields of the fund are optional for fixtures written before them. */
export type OwnerOfRow = { customerId: string | null; managedFundId?: string | null; managedFundName?: string | null };

/** FU36: the fund of the row, or null for a row of a Customer. */
export function fundOf(row: OwnerOfRow): FundOfRecord | null {
  return row.managedFundId ? { managedFundId: row.managedFundId, managedFundName: row.managedFundName ?? null } : null;
}

/** FU36: the cell of the Customer. On a row of a fund it is the fund, and `customer` is not drawn. */
export function OwnerCell({ row, customer }: { row: OwnerOfRow; customer: (customerId: string) => ReactNode }) {
  const fund = fundOf(row);
  return fund ? <FundLink record={fund} /> : row.customerId ? customer(row.customerId) : null;
}

/** FU35, FU36: a form of a Customer's account, opened by its address on an account of a fund. */
export function CustomersOnly() {
  return <Muted>This is an account of a managed fund. This form is for the account of a customer.</Muted>;
}

/** FU38: the rows of the Customers' pool first, then each fund's by the name of the fund, each in the order they came. */
export function inPoolOrder<T extends FundOfRecord>(rows: readonly T[]): T[] {
  return [...rows].sort((one, other) => (one.managedFundName ?? "").localeCompare(other.managedFundName ?? ""));
}

/** FU39: whose money or holdings a bank or custodian record is of. */
export const heldFor = (record: FundOfRecord) => record.managedFundName ?? "Customers";

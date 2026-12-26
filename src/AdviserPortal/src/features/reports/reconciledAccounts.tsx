import {
  type BankAccountParameter,
  reconciledBankAccount,
  type ReconciledPool,
  useGetBankReconciliationOverviewQuery,
} from "@/features/bankReconciliations/bankReconciliationsApi";
import {
  reconciledSafekeepingAccount,
  type ReconciledCustody,
  type SafekeepingAccountParameter,
  useGetCustodianReconciliationOverviewQuery,
} from "@/features/custodianReconciliations/custodianReconciliationsApi";

type Parameters = Record<string, unknown>;

/** The bank account a schedule of the Bank Reconciliation Report was stored with. */
export function storedBankAccount({ clientMoneyAccountId, fundBankAccountId }: Parameters): BankAccountParameter | null {
  if (typeof fundBankAccountId === "string") {
    return { fundBankAccountId };
  }
  return typeof clientMoneyAccountId === "string" ? { clientMoneyAccountId } : null;
}

/** The account at the custodian a schedule of the Custodian Reconciliation Report was stored with. */
export function storedSafekeepingAccount({ safekeepingAccountId, fundSafekeepingAccountId }: Parameters): SafekeepingAccountParameter | null {
  if (typeof fundSafekeepingAccountId === "string") {
    return { fundSafekeepingAccountId };
  }
  return typeof safekeepingAccountId === "string" ? { safekeepingAccountId } : null;
}

/** The id of an account, whichever field names it; "" with none. */
export function accountIdOf(account: BankAccountParameter | SafekeepingAccountParameter | null): string {
  return account ? Object.values(account)[0] : "";
}

/** adviser-portal-managed-funds FU40: a fund's account, "<currency> <account number> (<fund name>)". */
const fundAccountLabel = (account: { currency: string; accountNumber: string }, fundName: string | null) =>
  `${account.currency} ${account.accountNumber} (${fundName})`;

const inactive = (account: { isActive: boolean }) => (account.isActive ? "" : " (inactive)");

/** D52, FU40: a bank account in the select of the report. */
export function bankAccountLabel(row: ReconciledPool) {
  const account = reconciledBankAccount(row);
  return `${row.managedFundId ? fundAccountLabel(account, row.managedFundName) : `${account.currency} · ${account.accountNumber}`}${inactive(account)}`;
}

/** D131, FU40: an account at the custodian in the select of the report. */
export function safekeepingAccountLabel(row: ReconciledCustody) {
  const account = reconciledSafekeepingAccount(row);
  return `${
    row.managedFundId
      ? fundAccountLabel(account, row.managedFundName)
      : `${account.currency} · ${account.custodianName} · ${account.accountNumber}`
  }${inactive(account)}`;
}

/** Whether `ReconciledAccountParameters` says these parameters in words. */
export function namesReconciledAccount(parameters: Parameters) {
  return typeof parameters.fundBankAccountId === "string" || storedSafekeepingAccount(parameters) !== null;
}

/**
 * D131 (R18), FU40: the parameters of a schedule or a run of a reconciliation report in words: the account, and
 * ", a chosen run" when they name a run. An account the overview does not have shows nothing.
 */
export function ReconciledAccountParameters({ parameters }: { parameters: Parameters }) {
  return typeof parameters.fundBankAccountId === "string"
    ? <FundBankAccountWords parameters={parameters} />
    : <SafekeepingAccountWords parameters={parameters} />;
}

const chosenRun = (parameters: Parameters) => (typeof parameters.reconciliationId === "string" ? ", a chosen run" : "");

function FundBankAccountWords({ parameters }: { parameters: Parameters }) {
  const { data } = useGetBankReconciliationOverviewQuery();
  const entry = data?.items.find((item) => item.fundBankAccount?.id === parameters.fundBankAccountId);
  return entry ? <>{`${fundAccountLabel(reconciledBankAccount(entry), entry.managedFundName)}${chosenRun(parameters)}`}</> : null;
}

function SafekeepingAccountWords({ parameters }: { parameters: Parameters }) {
  const { data } = useGetCustodianReconciliationOverviewQuery();
  const id = accountIdOf(storedSafekeepingAccount(parameters));
  const entry = data?.items.find((item) => reconciledSafekeepingAccount(item).id === id);
  if (!entry) {
    return null;
  }
  const account = reconciledSafekeepingAccount(entry);
  return (
    <>
      {`${entry.managedFundId ? fundAccountLabel(account, entry.managedFundName) : `${account.currency} · ${account.accountNumber}`}${chosenRun(parameters)}`}
    </>
  );
}

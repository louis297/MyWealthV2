import { Muted, Section } from "@/components/portal";
import { AccountAdjustmentRequestsSection } from "@/features/adjustmentRequests/AccountAdjustmentRequestsSection";
import { useGetAdjustmentRequestsQuery } from "@/features/adjustmentRequests/adjustmentRequestsApi";
import { AccountTransfersSection } from "@/features/inKindTransfers/AccountTransfersSection";
import { openTransferStatuses } from "@/features/inKindTransfers/inKindTransferLabels";
import { useGetInKindTransfersQuery } from "@/features/inKindTransfers/inKindTransfersApi";
import { AccountOrdersSection } from "@/features/orders/AccountOrdersSection";
import { orderFilters } from "@/features/orders/orderLabels";
import { useGetOrdersQuery } from "@/features/orders/ordersApi";
import { AccountWithdrawalsSection } from "@/features/withdrawals/AccountWithdrawalsSection";
import { AccountInstructionsSection, waitingOf } from "@/features/unitDealing/AccountInstructionsSection";
import { useGetDealingInstructionsQuery } from "@/features/unitDealing/unitDealingApi";
import { useGetWithdrawalsQuery } from "@/features/withdrawals/withdrawalsApi";

/**
 * adviser-portal-page-structure PS11: the section In progress of the tab Overview of a Custodial account. It holds the
 * open orders (D69), the open transfers (D86), the open withdrawals (D44) and, for a TenantAdmin, the adjustments
 * waiting for approval (D105), each under its title and only when it has a row, as before. It reads the same lists as
 * its sections, so that it can say when none has a row. A ComplianceOfficer holds no read of orders, so the open orders
 * are not drawn for the role and not read (adviser-portal-compliance-officer-accounts CO4, CR1). An account of a managed
 * fund has no transfer and no withdrawal (`withMoves` is false; adviser-portal-managed-funds FU34), and no application or
 * redemption that waits (adviser-portal-fund-dealing UD19).
 */
export function AccountInProgressSection({
  accountId,
  withOrders,
  withMoves,
  withAdjustments,
}: {
  accountId: string;
  withOrders: boolean;
  withMoves: boolean;
  withAdjustments: boolean;
}) {
  const orders = useGetOrdersQuery({ accountId, status: orderFilters.Open.status }, { skip: !withOrders });
  const transfers = useGetInKindTransfersQuery({ accountId, status: openTransferStatuses }, { skip: !withMoves });
  const withdrawals = useGetWithdrawalsQuery({ accountId, status: "Requested,Approved,Sent" }, { skip: !withMoves });
  const instructions = useGetDealingInstructionsQuery(waitingOf(accountId), { skip: !withMoves });
  const adjustments = useGetAdjustmentRequestsQuery({ accountId, status: "Requested" }, { skip: !withAdjustments });
  const lists = [
    ...(withOrders ? [orders.data] : []),
    ...(withMoves ? [transfers.data, withdrawals.data, instructions.data] : []),
    ...(withAdjustments ? [adjustments.data] : []),
  ];
  const nothing = lists.every((list) => list !== undefined && list.items.length === 0);

  return (
    <Section title="In progress">
      {withOrders ? <AccountOrdersSection accountId={accountId} /> : null}
      {withMoves ? <AccountTransfersSection accountId={accountId} /> : null}
      {withMoves ? <AccountWithdrawalsSection accountId={accountId} /> : null}
      {withMoves ? <AccountInstructionsSection accountId={accountId} /> : null}
      {withAdjustments ? <AccountAdjustmentRequestsSection accountId={accountId} /> : null}
      {nothing ? <Muted>Nothing in progress.</Muted> : null}
    </Section>
  );
}

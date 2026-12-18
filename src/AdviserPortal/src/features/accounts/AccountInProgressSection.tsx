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
import { useGetWithdrawalsQuery } from "@/features/withdrawals/withdrawalsApi";

/**
 * adviser-portal-page-structure PS11: the section In progress of the tab Overview of a Custodial account. It holds the
 * open orders (D69), the open transfers (D86), the open withdrawals (D44) and, for a TenantAdmin, the adjustments
 * waiting for approval (D105), each under its title and only when it has a row, as before. It reads the same lists as
 * its sections, so that it can say when none has a row. A ComplianceOfficer holds no read of orders, so the open orders
 * are not drawn for the role and not read (adviser-portal-compliance-officer-accounts CO4, CR1).
 */
export function AccountInProgressSection({
  accountId,
  withOrders,
  withAdjustments,
}: {
  accountId: string;
  withOrders: boolean;
  withAdjustments: boolean;
}) {
  const orders = useGetOrdersQuery({ accountId, status: orderFilters.Open.status }, { skip: !withOrders });
  const transfers = useGetInKindTransfersQuery({ accountId, status: openTransferStatuses });
  const withdrawals = useGetWithdrawalsQuery({ accountId, status: "Requested,Approved,Sent" });
  const adjustments = useGetAdjustmentRequestsQuery({ accountId, status: "Requested" }, { skip: !withAdjustments });
  const lists = [
    ...(withOrders ? [orders.data] : []),
    transfers.data,
    withdrawals.data,
    ...(withAdjustments ? [adjustments.data] : []),
  ];
  const nothing = lists.every((list) => list !== undefined && list.items.length === 0);

  return (
    <Section title="In progress">
      {withOrders ? <AccountOrdersSection accountId={accountId} /> : null}
      <AccountTransfersSection accountId={accountId} />
      <AccountWithdrawalsSection accountId={accountId} />
      {withAdjustments ? <AccountAdjustmentRequestsSection accountId={accountId} /> : null}
      {nothing ? <Muted>Nothing in progress.</Muted> : null}
    </Section>
  );
}

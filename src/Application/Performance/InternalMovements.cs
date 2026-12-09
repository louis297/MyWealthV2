using MyWealthV2.Domain.Performance;

namespace MyWealthV2.Application.Performance;

/// <summary>
/// Customer-performance R11, read for any set of accounts that is measured (funds-under-management-report R8): a cash
/// <see cref="LegEffect.Flow"/> leg of a transfer or a conversion whose other cash leg is on another account of the
/// set, among the legs read, is <see cref="LegEffect.Internal"/>. Both legs have it. A leg whose other leg is outside
/// the set stays a flow.
/// </summary>
public static class InternalMovements
{
    /// <param name="flows">The legs of every account of the set, each with its <see cref="ReturnFlow.AccountId"/>.</param>
    public static IReadOnlyList<ReturnFlow> Mark(IReadOnlyList<ReturnFlow> flows)
    {
        ArgumentNullException.ThrowIfNull(flows);
        var accountsByTransaction = flows
            .Where(flow => flow.Effect == LegEffect.Flow && flow.InstrumentId is null)
            .GroupBy(flow => flow.TransactionId)
            .ToDictionary(group => group.Key, group => group.Select(flow => flow.AccountId).Distinct().Count());
        return flows.Select(flow =>
            {
                var otherLegInSet = flow.InstrumentId is null
                                    && accountsByTransaction.TryGetValue(flow.TransactionId, out var accountCount)
                                    && accountCount > 1;
                var effect = LegEffects.ForCustomer(flow.Effect, flow.BasisType ?? flow.Type, otherLegInSet);
                return effect == flow.Effect ? flow : flow with { Effect = effect };
            })
            .ToList();
    }
}

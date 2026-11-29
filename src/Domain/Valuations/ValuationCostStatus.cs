namespace MyWealthV2.Domain.Valuations;

/// <summary>
/// Cost-on-a-past-day §4.6: whether a valuation line has the cost of its day. <c>Known</c>: the cut walk has no fault
/// (R9). <c>WalkFault</c>: it has one, and the line has no cost figure (R10). <c>NotRecorded</c>: no cost was read, on a
/// stored line from before the slice (R22) or a position built without cost (R26).
/// </summary>
public enum ValuationCostStatus
{
    Known = 0,
    WalkFault = 1,
    NotRecorded = 2
}

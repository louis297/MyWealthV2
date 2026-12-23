using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Disclosure;

/// <summary>What the writes of a disclosure line share.</summary>
internal static class DisclosureLineWrites
{
    /// <summary>R21, R22: adds something beside the line of <paramref name="customer"/>; else 404. When another write of the line
    /// came first the line is looked at again, so a second acknowledgement is refused as such and a withdrawal still stands. A
    /// line changes at most twice, so this ends.</summary>
    public static async Task ChangeAsync(
        IApplicationDbContext db,
        User customer,
        Guid lineId,
        Func<DisclosureLine, DisclosureRefusal?> refusal,
        Action<DisclosureLine> change,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var line = await db.DisclosureLines.SingleOrDefaultAsync(
                           row => row.PublicId == lineId && row.CustomerId == customer.Id && row.TenantId == customer.TenantId,
                           cancellationToken)
                       ?? throw new NotFoundException("Disclosure line", lineId);
            if (refusal(line) is { } refused)
            {
                ThrowIfAny(refused);
            }

            change(line);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ClearTrackedChanges();
            }
        }
    }

    /// <summary>The refusals as 400s at their keys. A message names the field and the rule, never the value (R40).</summary>
    public static void ThrowIfAny(params IReadOnlyList<DisclosureRefusal> refusals)
    {
        if (refusals.Count > 0)
        {
            throw new Common.Exceptions.ValidationException(
                refusals.Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)));
        }
    }
}

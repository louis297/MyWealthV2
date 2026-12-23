using FluentValidation.Results;
using MyWealthV2.Domain.Disclosure;

namespace MyWealthV2.Application.Disclosure;

/// <summary>What the writes of a disclosure line share.</summary>
internal static class DisclosureLineWrites
{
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

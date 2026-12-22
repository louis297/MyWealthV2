using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Portfolios;

/// <summary>Portfolio-purpose R14: the suited profiles of a write, as the firm's current list spells them.</summary>
internal static class PortfolioPurposeProfiles
{
    /// <summary>The names of the list for the names sent, or a 400 at <c>SuitedProfiles</c> when one is not on the list.</summary>
    public static async Task<IReadOnlyList<string>> OfTheListAsync(
        IApplicationDbContext db, int tenantId, IReadOnlyList<string?> sent, CancellationToken cancellationToken)
    {
        if (sent.Count == 0)
        {
            return [];
        }

        var list = await CurrentRiskProfiles.NamesAsync(db, tenantId, cancellationToken);
        return sent
            .Select(name => list.FirstOrDefault(entry => string.Equals(entry, name?.Trim(), StringComparison.OrdinalIgnoreCase))
                            ?? throw new ValidationException(
                                [new ValidationFailure(nameof(Portfolio.SuitedProfiles), Portfolio.SuitedProfilesMessage)]))
            .ToList();
    }
}

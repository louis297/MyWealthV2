using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Domain.AdviceReviews;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R26 to R29: the caller, as a closed reason keeps them.</summary>
internal static class AdviceReviewCaller
{
    public static AdviceReviewCloser Of(ICurrentUser currentUser)
    {
        var id = PortfolioCaller.IdOf(currentUser);
        return new AdviceReviewCloser(id, currentUser.Person?.Name ?? id);
    }
}

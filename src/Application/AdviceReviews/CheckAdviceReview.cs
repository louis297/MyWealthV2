using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R24: <c>POST /users/customers/{customerId}/advice-review/check</c>, the check of R22 for this
/// Customer, in the request, whatever their status.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CheckAdviceReviewCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public override string ToString() => $"{nameof(CheckAdviceReviewCommand)} {{ CustomerId = {CustomerId} }}";
}

public class CheckAdviceReviewCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, AdviceReviewChecks checks, TimeProvider time)
    : IRequestHandler<CheckAdviceReviewCommand>
{
    public async Task Handle(CheckAdviceReviewCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        await checks.CheckAsync(customer.Id, time.GetUtcNow(), cancellationToken);
    }
}

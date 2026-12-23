namespace MyWealthV2.Domain.AdviceReviews;

/// <summary>Advice-review R26 to R29, §6: the caller whose write closes a reason: the PublicId as a text, since a SystemAdmin,
/// who has no Tenant, removes an assignment too, and the name as it is then.</summary>
public sealed record AdviceReviewCloser(string Id, string Name);

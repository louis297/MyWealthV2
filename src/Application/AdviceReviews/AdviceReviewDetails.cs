namespace MyWealthV2.Application.AdviceReviews;

// Advice-review §8.1: the detail of each kind, as the read of a reason returns it and as the reason keeps it.

internal sealed record ScheduledReviewDetail(DateOnly DueOn);

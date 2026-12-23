namespace MyWealthV2.Domain.Entities;

/// <summary>Advice-review R22, R25: when the platform last looked at the advice of a Customer. One row per Customer.</summary>
public class AdviceReviewCheck
{
    private AdviceReviewCheck()
    {
    }

    public int CustomerId { get; private set; }

    public int TenantId { get; private set; }

    public DateTimeOffset CheckedAt { get; private set; }

    public static AdviceReviewCheck Start(int tenantId, int customerId, DateTimeOffset at) =>
        new() { TenantId = tenantId, CustomerId = customerId, CheckedAt = at };

    public void Checked(DateTimeOffset at) => CheckedAt = at;
}

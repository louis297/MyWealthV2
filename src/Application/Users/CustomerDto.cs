using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Users;

public sealed class CustomerDto
{
    public required Guid Id { get; init; }

    public required Guid TenantId { get; init; }

    public required Guid AdviserId { get; init; }

    public required string Name { get; init; }

    public required string Email { get; init; }

    public required string Status { get; init; }

    public required bool IsActive { get; init; }

    public required string RowVersion { get; init; }

    public required DateTimeOffset Created { get; init; }

    /// <summary>Due-diligence-decision R42: the state of the Customer's due diligence record.</summary>
    public required CustomerDueDiligenceDto DueDiligence { get; init; }

    /// <summary>Due-diligence-decision R38, R42: the Customer has a restriction in force. Never the reason.</summary>
    public required bool Restricted { get; init; }

    public static CustomerDto From(
        User user, Tenant tenant, User adviser, CustomerDueDiligenceDto dueDiligence, bool restricted) => new()
    {
        Id = user.PublicId,
        TenantId = tenant.PublicId,
        AdviserId = adviser.PublicId,
        Name = user.Name,
        Email = user.Email,
        Status = ToCamelCase(user.Status.ToString()),
        IsActive = user.IsActive,
        RowVersion = Convert.ToBase64String(user.RowVersion ?? []),
        Created = user.Created,
        DueDiligence = dueDiligence,
        Restricted = restricted
    };

    private static string ToCamelCase(string value) =>
        string.IsNullOrEmpty(value) ? value : char.ToLowerInvariant(value[0]) + value[1..];
}

/// <summary>Due-diligence-decision R42: the status of a record, the change beside an approval and since when; no rating,
/// no level and no name of a person.</summary>
public sealed record CustomerDueDiligenceDto(string Status, string? Change, DateTimeOffset? Since)
{
    public static CustomerDueDiligenceDto None { get; } = new("None", null, null);

    /// <summary>Due-diligence-review R40: whether the record has an open review reason.</summary>
    public bool ReviewDue { get; init; }
}

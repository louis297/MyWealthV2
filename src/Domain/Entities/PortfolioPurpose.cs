namespace MyWealthV2.Domain.Entities;

/// <summary>Portfolio-purpose R12, R18: what a firm states that a new portfolio is for, and when and by whom. Each part is
/// optional.</summary>
public sealed record PortfolioPurpose(
    string? Description, string? Objective, IReadOnlyList<string> SuitedProfiles, DateTimeOffset StatedAt, PurposeAuthor? StatedBy = null);

/// <summary>Portfolio-purpose R20: who stated what a portfolio is for, with the name as it is then. The id is null for a
/// SystemAdmin, who has no Tenant.</summary>
public sealed record PurposeAuthor(int? UserId, string Name);

/// <summary>Why a purpose cannot be stored: the field it belongs to and the message.</summary>
public sealed record PortfolioPurposeRefusal(string Field, string Message);

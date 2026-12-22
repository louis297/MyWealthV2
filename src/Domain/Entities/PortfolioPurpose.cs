namespace MyWealthV2.Domain.Entities;

/// <summary>Portfolio-purpose R12, R18: what a firm states that a new portfolio is for, and when. Each part is optional.</summary>
public sealed record PortfolioPurpose(
    string? Description, string? Objective, IReadOnlyList<string> SuitedProfiles, DateTimeOffset StatedAt);

/// <summary>Why a purpose cannot be stored: the field it belongs to and the message.</summary>
public sealed record PortfolioPurposeRefusal(string Field, string Message);

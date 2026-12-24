using System.Linq.Expressions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>
/// Risk-profiles R6, R7: the versions of the risk questionnaire of a Tenant, from the rows, or the starting questionnaire from
/// the constant for a Tenant that has none. Every query names the Tenant; the tenant filter is not relied on, because a
/// SystemAdmin has no Tenant.
/// </summary>
internal static class RiskQuestionnaireReader
{
    /// <summary>R1: any Tenant for a SystemAdmin, a disabled one too; the caller's own for everyone else. Another Tenant's id is
    /// answered as one that does not exist.</summary>
    public static async Task<Tenant> TenantAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid tenantId, CancellationToken cancellationToken)
    {
        var tenants = db.Tenants.IgnoreQueryFilters().AsNoTracking().Where(row => row.PublicId == tenantId);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            tenants = tenants.Where(row => row.Id == currentUser.TenantId);
        }

        return await tenants.SingleOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Tenant", tenantId);
    }

    /// <summary>R6: the version with the highest number.</summary>
    public static async Task<RiskQuestionnaireVersion> CurrentAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        await StoredAsync(
            db, tenantId, await CurrentNumberAsync(db, tenantId, cancellationToken), cancellationToken)
        ?? RiskQuestionnaireVersion.Starting(tenantId);

    /// <summary>R7: the current version as a row, for a command that needs one. A Tenant that has none gets the starting
    /// questionnaire as version 1, stored by the caller's save. The caller holds the lock on the Tenant.</summary>
    public static async Task<RiskQuestionnaireVersion> CurrentForWriteAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken)
    {
        var number = await CurrentNumberAsync(db, tenantId, cancellationToken);
        if (await StoredAsync(db, tenantId, number, cancellationToken) is { } stored)
        {
            return stored;
        }

        var starting = RiskQuestionnaireVersion.Starting(tenantId);
        db.RiskQuestionnaireVersions.Add(starting);
        return starting;
    }

    /// <summary>The version with <paramref name="number"/>, or null when the Tenant has none.</summary>
    public static async Task<RiskQuestionnaireVersion?> VersionAsync(
        IApplicationDbContext db, int tenantId, int number, CancellationToken cancellationToken) =>
        await StoredAsync(db, tenantId, number, cancellationToken)
        ?? (number == RiskQuestionnaireVersion.StartingNumber ? RiskQuestionnaireVersion.Starting(tenantId) : null);

    /// <summary>R21: the stored version with <paramref name="number"/> when a later one followed it and it takes answers that
    /// were given on <paramref name="statedOn"/>; null for a number the Tenant has no earlier version of, and for a day after
    /// the day on which the version after it was written. An earlier version is always stored: the write of the second one
    /// stores the first (R7).</summary>
    public static async Task<RiskQuestionnaireVersion?> EarlierForAnswersOfAsync(
        IApplicationDbContext db, int tenantId, int number, DateOnly statedOn, CancellationToken cancellationToken)
    {
        var replacedAt = await db.RiskQuestionnaireVersions.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.Number == number + 1)
            .Select(row => (DateTimeOffset?)row.Created)
            .SingleOrDefaultAsync(cancellationToken);
        return replacedAt is not null && RiskQuestionnaireVersion.TakesAnswersOf(statedOn, replacedAt)
            ? await StoredAsync(db, tenantId, number, cancellationToken)
            : null;
    }

    /// <summary>The number of the current version, 1 while none is stored.</summary>
    public static async Task<int> CurrentNumberAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        await db.RiskQuestionnaireVersions.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId)
            .MaxAsync(row => (int?)row.Number, cancellationToken)
        ?? RiskQuestionnaireVersion.StartingNumber;

    private static Task<RiskQuestionnaireVersion?> StoredAsync(
        IApplicationDbContext db, int tenantId, int number, CancellationToken cancellationToken) =>
        LoadAsync(db, row => row.TenantId == tenantId && row.Number == number, cancellationToken);

    /// <summary>A stored version whole. Tracked, so that the second query completes the first: one query would return every
    /// answer once per profile.</summary>
    private static async Task<RiskQuestionnaireVersion?> LoadAsync(
        IApplicationDbContext db, Expression<Func<RiskQuestionnaireVersion, bool>> which, CancellationToken cancellationToken)
    {
        var rows = db.RiskQuestionnaireVersions.IgnoreQueryFilters().Where(which);
        var version = await rows.Include(row => row.Profiles).SingleOrDefaultAsync(cancellationToken);
        if (version is not null)
        {
            await rows.Include(row => row.Questions).ThenInclude(question => question.Answers).LoadAsync(cancellationToken);
        }

        return version;
    }
}

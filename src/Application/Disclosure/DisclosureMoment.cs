using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure R24, §7: what the state of the disclosure of some Customers of one Tenant is worked out from: the versions
/// of the firm's statement, those of the statements of their Advisers, and their lines. The read of a Customer's disclosures,
/// the read of an advice record and the give all take the state from here, so that the three never disagree.
/// </summary>
internal sealed class DisclosureMoment
{
    private readonly IReadOnlyList<DisclosureStatementVersion> _statementVersions;
    private readonly ILookup<int, AdviserStatementVersion> _adviserVersions;
    private readonly ILookup<int, DisclosureLine> _lines;
    private readonly IReadOnlyDictionary<int, int?> _advisers;

    private DisclosureMoment(
        IReadOnlyList<DisclosureStatementVersion> statementVersions,
        ILookup<int, AdviserStatementVersion> adviserVersions,
        ILookup<int, DisclosureLine> lines,
        IReadOnlyDictionary<int, int?> advisers)
    {
        _statementVersions = statementVersions;
        _adviserVersions = adviserVersions;
        _lines = lines;
        _advisers = advisers;
    }

    /// <summary>R26: the Adviser of each Customer is the one of the moment, or <paramref name="adviserId"/> when a give names the
    /// Adviser who gave the advice.</summary>
    public static async Task<DisclosureMoment> ReadAsync(
        IApplicationDbContext db,
        int tenantId,
        IReadOnlyCollection<int> customerIds,
        CancellationToken cancellationToken,
        int? adviserId = null)
    {
        var advisers = await db.Users.AsNoTracking()
            .Where(user => user.TenantId == tenantId && customerIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => adviserId ?? user.AdviserId, cancellationToken);
        var adviserIds = advisers.Values.OfType<int>().Distinct().ToList();
        var adviserVersions = await db.AdviserStatementVersions.AsNoTracking()
            .Where(version => version.TenantId == tenantId && adviserIds.Contains(version.AdviserId))
            .ToListAsync(cancellationToken);
        var lines = await DisclosureLineReader.Whole(db).AsNoTracking()
            .Where(line => line.TenantId == tenantId && customerIds.Contains(line.CustomerId))
            .ToListAsync(cancellationToken);
        return new DisclosureMoment(
            await DisclosureReader.StatementVersionsAsync(db, tenantId, cancellationToken),
            adviserVersions.ToLookup(version => version.AdviserId),
            lines.ToLookup(line => line.CustomerId),
            advisers);
    }

    /// <summary>Every line of the Customer, withdrawn ones too.</summary>
    public IReadOnlyList<DisclosureLine> LinesOf(int customerId) => _lines[customerId].ToList();

    /// <summary>The state of the moment, or as of <paramref name="day"/> (R29).</summary>
    public DisclosureState StateOf(int customerId, DateOnly? day = null) => DisclosureStates.Of(
        _statementVersions,
        _advisers.GetValueOrDefault(customerId) is { } adviser ? _adviserVersions[adviser].ToList() : [],
        LinesOf(customerId),
        day);
}

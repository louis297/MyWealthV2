using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R37: the disclosure lines of a Customer, and the item of one.</summary>
internal static class DisclosureLineReader
{
    /// <summary>The lines of one Customer of one Tenant, with the versions they name and without their texts.</summary>
    public static IQueryable<DisclosureLine> Of(IApplicationDbContext db, User customer) =>
        db.DisclosureLines
            .Include(line => line.Sections)
            .Include(line => line.StatementVersion)
            .Include(line => line.AdviserStatementVersion)
            .Where(line => line.CustomerId == customer.Id && line.TenantId == customer.TenantId);

    /// <summary>R37: the line of <paramref name="customer"/> whole; else 404.</summary>
    public static async Task<DisclosureLineDto> ItemAsync(
        IApplicationDbContext db, User customer, Guid lineId, CancellationToken cancellationToken)
    {
        var line = await Of(db, customer).AsNoTracking()
                       .Include(row => row.StatementVersion!.Sections)
                       .SingleOrDefaultAsync(row => row.PublicId == lineId, cancellationToken)
                   ?? throw new NotFoundException("Disclosure line", lineId);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == line.TenantId, cancellationToken);
        var people = await PeopleAsync(db, [line], cancellationToken);
        var sections = line.SectionsInOrder();
        return new DisclosureLineDto(
            line.PublicId,
            line.GivenOn,
            line.Channel.ToString(),
            line.InWriting,
            line.WrittenOffered,
            tenant.FirmDetails.Name ?? tenant.Name,
            line.StatementVersion is { } statement
                ? new DisclosureLineStatementDto(
                    statement.Number,
                    sections.Select(section => new DisclosureLineSectionDto(
                            section.ToString(),
                            DisclosureSections.StageOf(section).ToString(),
                            statement.SectionOf(section)!.Text))
                        .ToList())
                : null,
            sections.Contains(DisclosureSection.Fees)
                ? await DisclosureReader.FeeRatesAsync(db, line.TenantId, line.GivenOn, cancellationToken)
                : null,
            line.AdviserStatementVersion is { } adviser
                ? new DisclosureLineAdviserDto(
                    people[adviser.AdviserId], line.AdviserName!, adviser.Number, adviser.FinancialAdviser, adviser.Reliability)
                : null,
            line.Note,
            new PersonRefDto(people[line.RecordedByUserId], line.RecordedByName),
            line.RecordedAt,
            line is
            {
                AcknowledgedOn: { } on, AcknowledgedChannel: { } channel, AcknowledgedByUserId: { } heardBy,
                AcknowledgedByName: { } heardByName, AcknowledgedAt: { } heardAt
            }
                ? new DisclosureAcknowledgementDto(
                    on, channel.ToString(), line.AcknowledgementNote, new PersonRefDto(people[heardBy], heardByName), heardAt)
                : null,
            line is { WithdrawnByUserId: { } by, WithdrawnByName: { } byName, WithdrawnAt: { } at, WithdrawalNote: { } note }
                ? new DisclosureWithdrawalDto(new PersonRefDto(people[by], byName), at, note)
                : null);
    }

    /// <summary>The PublicId of every person that <paramref name="lines"/> name. The names are those the lines kept.</summary>
    public static async Task<IReadOnlyDictionary<int, Guid>> PeopleAsync(
        IApplicationDbContext db, IReadOnlyCollection<DisclosureLine> lines, CancellationToken cancellationToken)
    {
        var ids = lines
            .SelectMany(line => new[]
            {
                line.RecordedByUserId, line.AcknowledgedByUserId, line.WithdrawnByUserId, line.AdviserStatementVersion?.AdviserId
            })
            .OfType<int>().Distinct().ToList();
        return await db.Users.AsNoTracking().Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
    }
}

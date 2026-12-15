using System.Globalization;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-screening R1, R10, R15: <c>POST …/due-diligence/parties/{partyId}/screenings</c>, the statement of a
/// person of the firm that they searched for the party themselves. A class whose <see cref="ToString"/> names the
/// Customer and the party only, never what was searched or found (R57).
/// </summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordOwnSearchCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    public string? Searched { get; init; }

    /// <summary>R15: a day as <c>yyyy-MM-dd</c>.</summary>
    public string? SearchedOn { get; init; }

    public List<OwnSearchHitBody?>? Hits { get; init; }

    /// <summary>R15: the row version of the record, so that the search is of the particulars the person read.</summary>
    public string? RowVersion { get; init; }

    public override string ToString() =>
        $"{nameof(RecordOwnSearchCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

/// <summary>R15: one entry of <c>hits</c>: what the person found.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class OwnSearchHitBody
{
    public string? Kind { get; init; }

    public string? Name { get; init; }

    public string? ListName { get; init; }

    public string? Detail { get; init; }

    /// <summary>A day as <c>yyyy-MM-dd</c>, or null.</summary>
    public string? DateOfBirth { get; init; }

    public string? Country { get; init; }

    public override string ToString() => nameof(OwnSearchHitBody);
}

public class RecordOwnSearchCommandValidator : AbstractValidator<RecordOwnSearchCommand>
{
    public const int MaxHits = 20;

    public const string HitsMessage =
        "Hits must list 0 to 20 entries, each with a kind of PoliticallyExposedPerson or Sanctions, a name and a list name of 1 to 200 characters, a detail of 1 to 1,000 characters, and optionally a date of birth as yyyy-MM-dd and a country code.";

    public RecordOwnSearchCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R57).
        RuleFor(command => command.Searched)
            .Must(searched => DueDiligenceRecord.Text(searched, DueDiligenceScreening.SearchedMaxLength) is not null)
            .WithMessage(DueDiligenceScreening.SearchedMessage);
        RuleFor(command => command.SearchedOn)
            .Must(searchedOn => OwnSearchBodies.Day(searchedOn) is { } day
                                && EvidenceDays.IsTypedDay(day, EvidenceReader.Today(time)))
            .WithMessage(DueDiligenceScreening.SearchedOnMessage);
        RuleFor(command => command.Hits)
            .Must(hits => OwnSearchBodies.Entries(hits) is not null)
            .WithMessage(HitsMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

/// <summary>Reads the body of an own search.</summary>
public static class OwnSearchBodies
{
    /// <summary>A day of the calendar as <c>yyyy-MM-dd</c>, or null.</summary>
    public static DateOnly? Day(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;

    /// <summary>R15: the entries of <c>hits</c>, trimmed, or null when the list or an entry has the wrong shape.</summary>
    public static IReadOnlyList<ScreeningEntry>? Entries(IReadOnlyList<OwnSearchHitBody?>? hits)
    {
        if (hits is null || hits.Count > RecordOwnSearchCommandValidator.MaxHits)
        {
            return null;
        }

        var entries = new List<ScreeningEntry>(hits.Count);
        foreach (var hit in hits)
        {
            if (hit is null
                || !Enum.TryParse<ScreeningHitKind>(hit.Kind, ignoreCase: false, out var kind)
                || !Enum.IsDefined(kind)
                || hit.Kind != kind.ToString())
            {
                return null;
            }

            var name = DueDiligenceRecord.Text(hit.Name, ScreeningEntry.NameMaxLength);
            var listName = DueDiligenceRecord.Text(hit.ListName, ScreeningEntry.ListNameMaxLength);
            var detail = DueDiligenceRecord.Text(hit.Detail, ScreeningEntry.DetailMaxLength);
            DateOnly? dateOfBirth = null;
            if (hit.DateOfBirth is not null)
            {
                dateOfBirth = Day(hit.DateOfBirth);
                if (dateOfBirth is null)
                {
                    return null;
                }
            }

            if (name is null || listName is null || detail is null
                || (hit.Country is not null && !Domain.Instruments.Countries.IsKnown(hit.Country)))
            {
                return null;
            }

            entries.Add(new ScreeningEntry(kind, name!, dateOfBirth, hit.Country, listName!, detail, null));
        }

        return entries;
    }
}

public class RecordOwnSearchCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<RecordOwnSearchCommand, Guid>
{
    public async Task<Guid> Handle(RecordOwnSearchCommand request, CancellationToken cancellationToken)
    {
        var (customer, record, party) = await EvidenceReader.PartyAsync(
            db, currentUser, request.CustomerId, request.PartyId, cancellationToken);

        // R15: the particulars the person had in front of them.
        if (!string.Equals(Convert.ToBase64String(record.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var submission = record.CurrentSubmission;

        // Due-diligence-entities R32: a party in the current submission; a former one is not screened.
        if (!submission.Holds(party))
        {
            throw new ValidationException([new ValidationFailure("Party", RecordIdentityVerificationCommandHandler.NotInSubmissionMessage)]);
        }

        var particulars = submission.ParticularsOf(party);
        if (party.Kind != PartyKind.Person || ScreenedParticulars.Of(particulars) is null)
        {
            throw new ValidationException([new ValidationFailure("Party", DueDiligenceScreening.NoParticularsMessage)]);
        }

        var at = timeProvider.GetUtcNow();
        var screening = DueDiligenceScreening.OwnSearch(
            customer.TenantId!.Value,
            record.Id,
            party.Id,
            submission.Id,
            particulars,
            request.Searched,
            OwnSearchBodies.Day(request.SearchedOn)!.Value,
            DueDiligenceActions.Caller(currentUser),
            at);
        var entries = OwnSearchBodies.Entries(request.Hits)!;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.DueDiligenceScreenings.Add(screening);
            await db.SaveChangesAsync(token);

            // R15: each entry becomes a hit of the party, Open, decided with the actions of §4.5.
            foreach (var entry in entries)
            {
                db.ScreeningHits.Add(ScreeningHit.Open(screening, null, entry, at));
            }

            await db.SaveChangesAsync(token);
        }, cancellationToken);
        return screening.PublicId;
    }
}

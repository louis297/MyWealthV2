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
        _ = time;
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
        return null;
    }
}

public class RecordOwnSearchCommandHandler
    : IRequestHandler<RecordOwnSearchCommand, Guid>
{
    public async Task<Guid> Handle(RecordOwnSearchCommand request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}

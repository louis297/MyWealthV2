using System.Globalization;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R17, R18: the document that a create and a save carry.</summary>
public interface IAdviceRecordDocument
{
    string? Title { get; }

    AdviceScopeBody? Scope { get; }

    Guid? Replaces { get; }

    string? ChangeFromEarlier { get; }

    List<AdviceRecommendationBody?>? Recommendations { get; }

    string? OtherAdvice { get; }

    AdviceConductBody? Conduct { get; }

    /// <summary>Goal-projections R27.</summary>
    List<GoalProjectionBody?>? Projections { get; }
}

/// <summary>R10: the nature and scope as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AdviceScopeBody
{
    public string? Text { get; init; }

    public string? Limits { get; init; }

    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? ExplainedOn { get; init; }
}

/// <summary>R15: the firm's part as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AdviceConductBody
{
    public string? Conflicts { get; init; }

    public string? ExtraCare { get; init; }
}

/// <summary>R11 to R13: a recommendation as sent, with the id the read returned, or none for a new one.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AdviceRecommendationBody
{
    public Guid? Id { get; init; }

    public Guid? AccountId { get; init; }

    public string? Action { get; init; }

    public Guid? PortfolioId { get; init; }

    public List<Guid>? GoalIds { get; init; }

    public string? Reasons { get; init; }

    public string? Benefits { get; init; }

    public string? Risks { get; init; }

    public string? Alternatives { get; init; }

    public string? WhatChanges { get; init; }

    public string? DepartureReason { get; init; }
}

/// <summary>The document of a write as the content the domain takes, and what a validator refuses of it.</summary>
internal static class AdviceRecordDocuments
{
    /// <summary>A day or a name of a list that cannot be read is <c>null</c>.</summary>
    public static AdviceRecordContent Content(IAdviceRecordDocument document) => new(
        document.Title,
        document.Scope is { } scope ? new AdviceScope(scope.Text, scope.Limits, Day(scope.ExplainedOn)) : null,
        document.Replaces,
        document.ChangeFromEarlier,
        document.Recommendations?.Select(Entry).ToList(),
        document.OtherAdvice,
        document.Conduct is { } conduct ? new AdviceConduct(conduct.Conflicts, conduct.ExtraCare) : null,
        document.Projections?.Select(body => (body ?? new GoalProjectionBody()).Inputs()).ToList());

    /// <summary>R9 to R16: the refusals of the shape, a day that cannot be read or is after the day after the current UTC day,
    /// and a currency of a projection that is not enabled (goal-projections R28). The ids are looked up by the handler
    /// (<see cref="AdviceReferenceReader"/>).</summary>
    public static IEnumerable<AdviceRefusal> Refusals(IAdviceRecordDocument document, TimeProvider time, ICurrencyCatalog catalog)
    {
        var content = Content(document);
        var refusals = content.Refusals().Concat(content.Projections
            .SelectMany(inputs => GoalProjectionInputChecks.Refusals(inputs, catalog))
            .Select(refusal => new AdviceRefusal(nameof(document.Projections), refusal.Message)));
        if (document.Scope?.ExplainedOn is { } sent && !(Day(sent) <= LatestDay(time)))
        {
            refusals = refusals.Append(new AdviceRefusal(nameof(document.Scope), AdviceRecordContent.ScopeExplainedOnMessage));
        }

        return refusals.Distinct();
    }

    /// <summary>The day after the current UTC day: it is that day already in New Zealand.</summary>
    public static DateOnly LatestDay(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).AddDays(1);

    public static DateOnly? Day(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    public static T? Name<T>(string? text) where T : struct, Enum =>
        text is not null && Enum.GetNames<T>().Contains(text) ? Enum.Parse<T>(text) : null;

    private static AdviceRecommendationEntry Entry(AdviceRecommendationBody? body) =>
        new(Name<AdviceAction>(body?.Action), body?.AccountId, body?.PortfolioId, body?.Id)
        {
            GoalIds = body?.GoalIds ?? [],
            Reasons = body?.Reasons,
            Benefits = body?.Benefits,
            Risks = body?.Risks,
            Alternatives = body?.Alternatives,
            WhatChanges = body?.WhatChanges,
            DepartureReason = body?.DepartureReason
        };
}

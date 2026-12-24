using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>
/// Risk-profiles R1, R15 to R19: <c>POST /tenants/{tenantId}/risk-questionnaire/preview</c>, what a set of answers gives. It
/// names no Customer and stores nothing. A class, not a record, with a <see cref="ToString"/> that names the request only, so
/// the request log prints none of the answers (R35).
/// </summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class PreviewRiskOutcomeQuery : IRequest<RiskOutcomeDto>
{
    public const string VersionMessage = "Version must be a version of the firm's risk questionnaire.";

    // Not public, so that a body that names it is refused.
    internal Guid TenantId { get; private set; }

    public int? Version { get; init; }

    public List<RiskAnswerChoiceBody?>? Answers { get; init; }

    /// <summary>Takes the Tenant from the route.</summary>
    public PreviewRiskOutcomeQuery For(Guid tenantId)
    {
        TenantId = tenantId;
        return this;
    }

    public override string ToString() => nameof(PreviewRiskOutcomeQuery);
}

/// <summary>Risk-profiles R21: the answer chosen to a question as sent, both by their number.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RiskAnswerChoiceBody
{
    public int? Question { get; init; }

    public int? Answer { get; init; }

    /// <summary>The choices as the domain takes them. A number that is missing is 0, which no question and no answer
    /// has.</summary>
    internal static List<RiskAnswerChoice> Choices(IEnumerable<RiskAnswerChoiceBody?>? sent) =>
        (sent ?? []).Select(row => new RiskAnswerChoice(row?.Question ?? 0, row?.Answer ?? 0)).ToList();
}

/// <summary>Risk-profiles R19: what the firm's own table gives for the answers.</summary>
public sealed record RiskOutcomeDto(
    int Version, int Score, string ScoreProfile, string? Ceiling, IReadOnlyList<int> CeilingFrom, string WorkedOutProfile);

public class PreviewRiskOutcomeQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<PreviewRiskOutcomeQuery, RiskOutcomeDto>
{
    public async Task<RiskOutcomeDto> Handle(PreviewRiskOutcomeQuery request, CancellationToken cancellationToken)
    {
        var tenant = await RiskQuestionnaireReader.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        // R19: any version of the Tenant. An earlier one is previewed for an assessment of it that is recorded again (R21).
        var version = request.Version is { } number
            ? await RiskQuestionnaireReader.VersionAsync(db, tenant.Id, number, cancellationToken)
            : null;
        if (version is null)
        {
            throw Refused(nameof(request.Version), PreviewRiskOutcomeQuery.VersionMessage);
        }

        var answers = RiskAnswerChoiceBody.Choices(request.Answers);
        if (version.AnswersRefusal(answers) is { } refusal)
        {
            throw Refused(refusal.Field, refusal.Message);
        }

        var outcome = version.Outcome(answers);
        return new RiskOutcomeDto(
            version.Number, outcome.Score, outcome.ScoreProfile.Name, outcome.Ceiling?.Name, outcome.CeilingFrom,
            outcome.WorkedOutProfile.Name);
    }

    private static Common.Exceptions.ValidationException Refused(string field, string message) =>
        new([new ValidationFailure(field, message)]);
}

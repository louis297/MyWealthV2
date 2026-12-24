using System.Globalization;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>
/// Risk-profiles R2 to R4, R21 to R25: <c>POST /users/customers/{customerId}/risk-profile/assessments</c>, an assessment whole.
/// A field the spec does not name is refused. A class, not a record, with a <see cref="ToString"/> that names the Customer
/// only, so the request log prints none of its values (R35).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordRiskProfileAssessmentCommand : IRequest<Guid>
{
    // Not public, so that a body that names it is refused.
    internal Guid CustomerId { get; private set; }

    /// <summary>R21: the current version of the Tenant, or an earlier one for answers of its time.</summary>
    public int? QuestionnaireVersion { get; init; }

    /// <summary>R22: a day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? StatedOn { get; init; }

    public List<RiskAnswerChoiceBody?>? Answers { get; init; }

    /// <summary>R23: a profile of the version, or null for the worked-out one.</summary>
    public string? Profile { get; init; }

    public string? Reason { get; init; }

    public string? Note { get; init; }

    /// <summary>Takes the Customer from the route.</summary>
    public RecordRiskProfileAssessmentCommand For(Guid customerId)
    {
        CustomerId = customerId;
        return this;
    }

    public override string ToString() => $"{nameof(RecordRiskProfileAssessmentCommand)} {{ CustomerId = {CustomerId} }}";

    internal DateOnly? StatedDay() =>
        DateOnly.TryParseExact(StatedOn, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
}

public class RecordRiskProfileAssessmentCommandValidator : AbstractValidator<RecordRiskProfileAssessmentCommand>
{
    public const string QuestionnaireVersionMessage =
        "QuestionnaireVersion must be the current version of the firm's risk questionnaire, or an earlier version for answers given on or before the day the version after it was written.";

    public const string StatedOnMessage =
        "StatedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    private static readonly DateOnly EarliestDay = new(1900, 1, 1);

    public RecordRiskProfileAssessmentCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R35).
        RuleFor(command => command.QuestionnaireVersion).NotNull().WithMessage(QuestionnaireVersionMessage);
        RuleFor(command => command.StatedOn)
            .Must((command, _) => command.StatedDay() is { } day
                                  && day >= EarliestDay
                                  && day <= DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).AddDays(1))
            .WithMessage(StatedOnMessage);
        RuleFor(command => command.Note)
            .Must(note => RiskQuestionnaireContent.Normalise(note) is null or { Length: <= RiskProfileAssessment.TextMaxLength })
            .WithMessage(RiskProfileAssessment.NoteMessage);
    }
}

public class RecordRiskProfileAssessmentCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<RecordRiskProfileAssessmentCommand, Guid>
{
    public async Task<Guid> Handle(RecordRiskProfileAssessmentCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var tenantId = customer.TenantId!.Value;
        var by = currentUser.Person!.Id;
        var answers = RiskAnswerChoiceBody.Choices(request.Answers);
        var id = Guid.Empty;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();

            // R7, R13: under the lock the first assessment stores version 1 once, and the version stays the current one
            // until this assessment is committed.
            await db.LockTenantAsync(tenantId, token);
            var current = await RiskQuestionnaireReader.CurrentForWriteAsync(db, tenantId, token);
            var version = request.QuestionnaireVersion == current.Number
                ? current
                : await RiskQuestionnaireReader.EarlierForAnswersOfAsync(
                    db, tenantId, request.QuestionnaireVersion!.Value, request.StatedDay()!.Value, token)
                ?? throw new Common.Exceptions.ValidationException([new ValidationFailure(
                    nameof(request.QuestionnaireVersion),
                    RecordRiskProfileAssessmentCommandValidator.QuestionnaireVersionMessage)]);

            var refusals = RiskProfileAssessment.Refusals(version, answers, request.Profile, request.Reason);
            if (refusals.Count > 0)
            {
                throw new Common.Exceptions.ValidationException(
                    refusals.Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)));
            }

            var assessment = RiskProfileAssessment.Record(
                version, customer.Id, answers, request.StatedDay()!.Value, request.Profile, request.Reason, request.Note, by,
                time.GetUtcNow());
            db.RiskProfileAssessments.Add(assessment);
            await db.SaveChangesAsync(token);
            id = assessment.PublicId;
        }, cancellationToken);
        return id;
    }
}

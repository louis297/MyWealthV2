using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.RiskProfiles;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>
/// Risk-profiles R2, R26: <c>POST …/risk-profile/assessments/{assessmentId}/withdraw</c>, for an assessment that was recorded by
/// mistake. A class, not a record, with a <see cref="ToString"/> that names the Customer only, so the request log does not
/// print the note (R35).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WithdrawRiskProfileAssessmentCommand : IRequest
{
    // Not public, so that a body that names them is refused.
    internal Guid CustomerId { get; private set; }

    internal Guid AssessmentId { get; private set; }

    public string? Note { get; init; }

    /// <summary>Takes the Customer and the assessment from the route.</summary>
    public WithdrawRiskProfileAssessmentCommand For(Guid customerId, Guid assessmentId)
    {
        CustomerId = customerId;
        AssessmentId = assessmentId;
        return this;
    }

    public override string ToString() => $"{nameof(WithdrawRiskProfileAssessmentCommand)} {{ CustomerId = {CustomerId} }}";
}

public class WithdrawRiskProfileAssessmentCommandValidator : AbstractValidator<WithdrawRiskProfileAssessmentCommand>
{
    public WithdrawRiskProfileAssessmentCommandValidator()
    {
        RuleFor(command => command.Note)
            .Must(note => RiskQuestionnaireContent.Normalise(note) is { Length: <= RiskProfileAssessment.TextMaxLength })
            .WithMessage(RiskProfileAssessment.WithdrawalNoteMessage);
    }
}

public class WithdrawRiskProfileAssessmentCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WithdrawRiskProfileAssessmentCommand>
{
    public async Task Handle(WithdrawRiskProfileAssessmentCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var assessment = await RiskProfileReader.Of(db, customer)
                             .SingleOrDefaultAsync(row => row.PublicId == request.AssessmentId, cancellationToken)
                         ?? throw new NotFoundException("Risk profile assessment", request.AssessmentId);
        if (assessment.IsWithdrawn)
        {
            throw WithdrawnAlready();
        }

        assessment.Withdraw(currentUser.Person!.Id, time.GetUtcNow(), request.Note);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another withdrawal came first; nothing else changes an assessment.
            throw WithdrawnAlready();
        }
    }

    private static Common.Exceptions.ValidationException WithdrawnAlready() =>
        new([new ValidationFailure("Status", RiskProfileAssessment.WithdrawnMessage)]);
}

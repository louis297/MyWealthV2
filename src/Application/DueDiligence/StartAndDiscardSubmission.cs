using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-decision R11, R14: <c>POST /users/customers/{customerId}/due-diligence/submissions</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class StartDueDiligenceSubmissionCommand : IRequest<StartedSubmissionDto>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(StartDueDiligenceSubmissionCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>Due-diligence-decision R12: <c>POST /users/customers/{customerId}/due-diligence/discard</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DiscardDueDiligenceSubmissionCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(DiscardDueDiligenceSubmissionCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>R11: the number of the submission that was started.</summary>
public sealed record StartedSubmissionDto(int Number);

public class StartDueDiligenceSubmissionCommandValidator : AbstractValidator<StartDueDiligenceSubmissionCommand>
{
    public StartDueDiligenceSubmissionCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class DiscardDueDiligenceSubmissionCommandValidator : AbstractValidator<DiscardDueDiligenceSubmissionCommand>
{
    public DiscardDueDiligenceSubmissionCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class StartDueDiligenceSubmissionCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<StartDueDiligenceSubmissionCommand, StartedSubmissionDto>
{
    public async Task<StartedSubmissionDto> Handle(StartDueDiligenceSubmissionCommand request, CancellationToken cancellationToken)
    {
        var (_, record) = await DueDiligenceActions.LoadAsync(
            db, currentUser, request.CustomerId, request.RowVersion, cancellationToken);
        var caller = DueDiligenceActions.Caller(currentUser);
        var number = 0;
        DueDiligenceActions.Act(() => number = record.StartSubmission(caller, timeProvider.GetUtcNow()).Number);
        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
        return new StartedSubmissionDto(number);
    }
}

public class DiscardDueDiligenceSubmissionCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<DiscardDueDiligenceSubmissionCommand>
{
    public async Task Handle(DiscardDueDiligenceSubmissionCommand request, CancellationToken cancellationToken)
    {
        var (_, record) = await DueDiligenceActions.LoadAsync(
            db, currentUser, request.CustomerId, request.RowVersion, cancellationToken);
        var caller = DueDiligenceActions.Caller(currentUser);
        var withEvidence = await DueDiligenceActions.PartiesWithEvidenceAsync(db, record, cancellationToken);
        DueDiligenceActions.Act(() => record.Discard(caller, timeProvider.GetUtcNow(), withEvidence));
        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
    }
}

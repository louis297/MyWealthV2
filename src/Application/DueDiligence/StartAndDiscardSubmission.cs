using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-decision R11, R14: <c>POST /users/customers/{customerId}/due-diligence/submissions</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class StartDueDiligenceSubmissionCommand : IRequest<StartedSubmissionDto>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(StartDueDiligenceSubmissionCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>Due-diligence-decision R12: <c>POST /users/customers/{customerId}/due-diligence/discard</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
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

public class StartDueDiligenceSubmissionCommandHandler : IRequestHandler<StartDueDiligenceSubmissionCommand, StartedSubmissionDto>
{
    public Task<StartedSubmissionDto> Handle(StartDueDiligenceSubmissionCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class DiscardDueDiligenceSubmissionCommandHandler : IRequestHandler<DiscardDueDiligenceSubmissionCommand>
{
    public Task Handle(DiscardDueDiligenceSubmissionCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

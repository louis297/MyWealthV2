using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-screening R26 to R30: an action on a hit, <c>POST …/due-diligence/hits/{hitId}/{action}</c>. A class
/// whose <see cref="ToString"/> names the Customer and the hit only, never the note (R57).
/// </summary>
public abstract class ScreeningHitActionCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid HitId { get; set; }

    public string? Note { get; init; }

    /// <summary>R30: the row version of the hit that a read returned.</summary>
    public string? RowVersion { get; init; }

    public override string ToString() => $"{GetType().Name} {{ CustomerId = {CustomerId}, HitId = {HitId} }}";
}

/// <summary>R26: <c>…/match</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class MatchScreeningHitCommand : ScreeningHitActionCommand;

/// <summary>R27: <c>…/dismiss</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DismissScreeningHitCommand : ScreeningHitActionCommand;

/// <summary>R28: <c>…/confirm</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ConfirmScreeningHitCommand : ScreeningHitActionCommand;

/// <summary>R29: <c>…/reopen</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ReopenScreeningHitCommand : ScreeningHitActionCommand;

public class MatchScreeningHitCommandValidator : AbstractValidator<MatchScreeningHitCommand>;

public class DismissScreeningHitCommandValidator : AbstractValidator<DismissScreeningHitCommand>;

public class ConfirmScreeningHitCommandValidator : AbstractValidator<ConfirmScreeningHitCommand>;

public class ReopenScreeningHitCommandValidator : AbstractValidator<ReopenScreeningHitCommand>;

public class MatchScreeningHitCommandHandler : IRequestHandler<MatchScreeningHitCommand>
{
    public Task Handle(MatchScreeningHitCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public class DismissScreeningHitCommandHandler : IRequestHandler<DismissScreeningHitCommand>
{
    public Task Handle(DismissScreeningHitCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public class ConfirmScreeningHitCommandHandler : IRequestHandler<ConfirmScreeningHitCommand>
{
    public Task Handle(ConfirmScreeningHitCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

public class ReopenScreeningHitCommandHandler : IRequestHandler<ReopenScreeningHitCommand>
{
    public Task Handle(ReopenScreeningHitCommand request, CancellationToken cancellationToken) => throw new NotImplementedException();
}

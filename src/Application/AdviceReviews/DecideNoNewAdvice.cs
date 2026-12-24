using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>
/// Advice-review R29 to R31: <c>POST /users/customers/{customerId}/advice-review/decisions</c>, the statement of a person that
/// they looked at the advice of the Customer again and gave no new advice. A class whose <see cref="ToString"/> names the
/// Customer only, never the note (R51).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DecideNoNewAdviceCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public IReadOnlyList<Guid>? Reasons { get; init; }

    public string? Note { get; init; }

    public override string ToString() => $"{nameof(DecideNoNewAdviceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class DecideNoNewAdviceCommandValidator : AbstractValidator<DecideNoNewAdviceCommand>
{
    public DecideNoNewAdviceCommandValidator()
    {
        RuleFor(command => command.Reasons)
            .Must(reasons => reasons is { Count: <= NoNewAdviceDecision.MaxReasons } && reasons.Distinct().Count() == reasons.Count)
            .WithMessage(NoNewAdviceDecision.ReasonsMessage);
        RuleFor(command => command.Note).Must(NoNewAdviceDecision.IsNote).WithMessage(NoNewAdviceDecision.NoteMessage);
    }
}

public class DecideNoNewAdviceCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<DecideNoNewAdviceCommand, Guid>
{
    public async Task<Guid> Handle(DecideNoNewAdviceCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var tenantId = customer.TenantId!.Value;
        var ids = request.Reasons!;
        var reasons = await db.AdviceReviewReasons
            .Where(reason => reason.CustomerId == customer.Id && ids.Contains(reason.PublicId))
            .ToListAsync(cancellationToken);
        if (reasons.Count != ids.Count)
        {
            throw Refused(NoNewAdviceDecision.ReasonsMessage);
        }

        // R31: tracked, so that a write of it that comes after this read makes the save a 409.
        var factFind = await db.FactFinds.Include(row => row.Versions)
            .SingleOrDefaultAsync(row => row.CustomerId == customer.Id && row.TenantId == tenantId, cancellationToken);
        var assessment = await AdviceReviewReader.AssessmentAsync(db, tenantId, customer.Id, cancellationToken);
        var notInForce = await NotInForceAsync(reasons, cancellationToken);
        var by = currentUser.Person!;
        var at = time.GetUtcNow();
        NoNewAdviceDecision decision;
        try
        {
            decision = NoNewAdviceDecision.Decide(
                tenantId,
                customer.Id,
                new AdvicePerson(by.Id, by.Name),
                AdviceReviewCaller.Of(currentUser),
                request.Note,
                at,
                reasons.Select(reason => (reason, reason.AssignmentId is { } id && notInForce.Contains(id))).ToList(),
                await AdviceReviewReader.LookedAt(db, tenantId, customer.Id).AnyAsync(cancellationToken),
                factFind?.WorkingVersion.Id,
                assessment?.Id);
        }
        catch (DomainException exception)
        {
            // The validator refused every note that is not one.
            throw Refused(exception.Message);
        }

        if (factFind is not null)
        {
            // R31: the version stays as it is from here, and a write that read the fact find before now is stale.
            factFind.Keep(at);
            db.MarkModified(factFind);
        }

        db.AdviceReviewDecisions.Add(decision);
        await AdviceRecordWrites.SaveAsync(db, cancellationToken);
        return decision.PublicId;
    }

    /// <summary>R29: the assignments of the <see cref="AdviceReviewReasonKind.AdviceNotInForce"/> among
    /// <paramref name="reasons"/> whose advice link still reads <c>NotInForce</c> (advice-assignments R10).</summary>
    private async Task<IReadOnlySet<int>> NotInForceAsync(
        IEnumerable<AdviceReviewReason> reasons, CancellationToken cancellationToken)
    {
        var ids = reasons.Where(reason => reason.Kind == AdviceReviewReasonKind.AdviceNotInForce)
            .Select(reason => reason.AssignmentId!.Value)
            .Distinct()
            .ToList();
        if (ids.Count == 0)
        {
            return new HashSet<int>();
        }

        var assignments = await db.AccountPortfolioAssignments.AsNoTracking()
            .Include(assignment => assignment.AdviceLines)
            .Where(assignment => ids.Contains(assignment.Id))
            .ToListAsync(cancellationToken);
        var links = assignments.ToDictionary(row => row.Id, row => row.AdviceLinesLatestFirst().FirstOrDefault());
        var linked = await AdviceLinkReader.OfAsync(db, links.Values.OfType<AssignmentAdviceLink>(), cancellationToken);
        return assignments
            .Where(row => row.AdviceStatus(AdviceLinkReader.RecommendationOf(links[row.Id], linked)?.State) == AdviceLinkStatus.NotInForce)
            .Select(row => row.Id)
            .ToHashSet();
    }

    private static ValidationException Refused(string message) =>
        new([new ValidationFailure(nameof(DecideNoNewAdviceCommand.Reasons), message)]);
}

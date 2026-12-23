using FluentValidation.Results;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using System.Text.Json.Serialization;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Portfolios.Commands.LinkAssignmentAdvice;

/// <summary>
/// Advice-assignments R9: <c>POST /accounts/{id}/portfolio/advice</c>, a line on the Active assignment of the account. It
/// proposes no rebalance, changes no assignment, and the setting of the Tenant is not looked at (R15). A class, not a record,
/// with a <see cref="ToString"/> that carries no text (R24).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class LinkAssignmentAdviceCommand : IRequest
{
    // Not public, so that a body that names it is refused.
    internal Guid AccountId { get; private set; }

    public Guid? RecommendationId { get; init; }

    public string? AdviceNote { get; init; }

    /// <summary>Takes the account from the route.</summary>
    public LinkAssignmentAdviceCommand For(Guid accountId)
    {
        AccountId = accountId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(LinkAssignmentAdviceCommand)} {{ AccountId = {AccountId}, RecommendationId = {RecommendationId} }}";
}

public class LinkAssignmentAdviceCommandValidator : AbstractValidator<LinkAssignmentAdviceCommand>
{
    public LinkAssignmentAdviceCommandValidator()
    {
        RuleFor(command => command.AdviceNote)
            .Must(AssignmentAdviceLink.IsNote)
            .WithMessage(AssignmentAdviceLink.NoteMessage);
        RuleFor(command => command.AdviceNote)
            .Must(note => AssignmentAdviceLink.Normalise(note) is not null)
            .When(command => command.RecommendationId is null)
            .WithMessage(AssignmentAdviceLink.EmptyMessage);
    }
}

public class LinkAssignmentAdviceCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<LinkAssignmentAdviceCommand>
{
    public const string AssignmentMessage = "The account follows no portfolio.";

    public async Task Handle(LinkAssignmentAdviceCommand request, CancellationToken cancellationToken)
    {
        var account = await AccountScope.ManagedAccounts(db, currentUser)
            .SingleOrDefaultAsync(row => row.PublicId == request.AccountId, cancellationToken)
            ?? throw new NotFoundException("Account", request.AccountId);
        var by = currentUser.Person!;
        await db.ExecuteInTransactionAsync(async token =>
        {
            // The assignment is not replaced or removed while the line is added.
            await db.LockAccountAsync(account.Id, token);
            var assignment = await db.AccountPortfolioAssignments.SingleOrDefaultAsync(
                row => row.AccountId == account.Id && row.Status == AssignmentStatus.Active,
                token) ?? throw new ValidationException([new ValidationFailure("Assignment", AssignmentMessage)]);

            AdviceLinkReader.Linked? named = null;
            if (request.RecommendationId is { } recommendationId)
            {
                await db.LockTenantAsync(account.TenantId, token);
                named = await AdviceLinkReader.NamedAsync(db, account, recommendationId, token);
            }

            var now = time.GetUtcNow();
            assignment.LinkAdvice(new AdviceLinkEntry(named?.Id, request.AdviceNote, new AdvicePerson(by.Id, by.Name)), now);
            await AdviceReviewClosings.AdviceLinkedAsync(db, assignment, AdviceReviewCaller.Of(currentUser), now, token);
            await AdviceRecordWrites.SaveAsync(db, token);
        }, cancellationToken);
    }
}

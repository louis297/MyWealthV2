using MyWealthV2.Application.AccountClosures;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.Rebalances;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Portfolios.Commands.AssignPortfolio;

/// <summary>Portfolios R4, R5 and rebalances R10, R23: assigns a portfolio and proposes a rebalance (trigger
/// <c>Assign</c>). A failed plan still leaves the assignment Active.</summary>
[Authorize(Policy = Policies.TransactionsCreate)]
public class AssignPortfolioCommand : IRequest<RebalanceProposalDto>
{
    public Guid AccountId { get; set; }

    public Guid PortfolioId { get; init; }

    /// <summary>Advice-assignments R8: the recommendation of an advice record that the assignment follows, or none.</summary>
    public Guid? RecommendationId { get; init; }

    /// <summary>Advice-assignments R5, R8: why the assignment follows no advice or differs from it, or none.</summary>
    public string? AdviceNote { get; init; }

    /// <summary>Advice-assignments R1: naming advice takes <c>advice.manage</c> as well.</summary>
    internal bool NamesAdvice => RecommendationId is not null || AdviceNote is not null;

    /// <summary>Advice-assignments R24: the ids and no text, so the request log does not print the note.</summary>
    public override string ToString() =>
        $"{nameof(AssignPortfolioCommand)} {{ AccountId = {AccountId}, PortfolioId = {PortfolioId}, RecommendationId = {RecommendationId} }}";
}

public class AssignPortfolioCommandValidator : AbstractValidator<AssignPortfolioCommand>
{
    public AssignPortfolioCommandValidator()
    {
        RuleFor(command => command.AdviceNote)
            .Must(AssignmentAdviceLink.IsNote)
            .WithMessage(AssignmentAdviceLink.NoteMessage);
    }
}

public class AssignPortfolioCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ProposeRebalance proposals,
    TimeProvider time)
    : IRequestHandler<AssignPortfolioCommand, RebalanceProposalDto>
{
    public async Task<RebalanceProposalDto> Handle(AssignPortfolioCommand request, CancellationToken cancellationToken)
    {
        var found = await AccountScope.Writable(db, currentUser).AsNoTracking()
            .Where(row => row.PublicId == request.AccountId)
            .Select(row => new { row.Id, row.TenantId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Account", request.AccountId);
        if (request.NamesAdvice && !currentUser.Holds(Policies.AdviceManage))
        {
            throw new ForbiddenAccessException();
        }

        var portfolioId = await db.Portfolios.AsNoTracking()
            .Where(row => row.PublicId == request.PortfolioId && row.TenantId == found.TenantId)
            .Select(row => (int?)row.Id)
            .SingleOrDefaultAsync(cancellationToken);

        Rebalance? rebalance = null;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();

            // R33: everything the assign checks is read under its locks, the portfolio first and then the account, so that what
            // another caller wrote while it waited counts.
            if (portfolioId is { } id)
            {
                await db.LockPortfolioAsync(id, token);
            }

            await db.LockAccountAsync(found.Id, token);
            var account = await db.Accounts.SingleAsync(row => row.Id == found.Id, token);
            await EnsureTakesAPortfolioAsync(account, token);
            var portfolio = await db.Portfolios.SingleOrDefaultAsync(row => row.Id == portfolioId, token)
                            ?? throw new NotFoundException("Portfolio", request.PortfolioId);
            if (!portfolio.IsActive)
            {
                throw new RebalanceException("portfolio_inactive", "The portfolio is disabled.");
            }

            var current = await db.AccountPortfolioAssignments.SingleOrDefaultAsync(
                row => row.AccountId == account.Id && row.Status == AssignmentStatus.Active, token);
            if (current is not null && current.PortfolioId == portfolio.Id)
            {
                throw new AssignmentConflictException();
            }

            var now = time.GetUtcNow();
            var advice = await AdviceAsync(request, account, portfolio, now, token);

            // R23: a proposal of the assignment it replaces is cancelled, as unassign does (R22).
            if (await proposals.OpenAsync(account.Id, token) is { } open)
            {
                open.Cancel(RebalanceCancelReason.Unassigned, now, anyOrderLive: false);
            }

            var assignment = AccountPortfolioAssignment.Assign(
                current,
                account.TenantId,
                account.Id,
                portfolio.Id,
                PortfolioCaller.IdOf(currentUser),
                now,
                advice: advice);
            db.AccountPortfolioAssignments.Add(assignment);
            if (current is not null)
            {
                await AdviceReviewClosings.AssignmentEndedAsync(db, current, AdviceReviewCaller.Of(currentUser), now, token);
            }

            await AdviceRecordWrites.SaveAsync(db, token);
            rebalance = await proposals.ProposeAsync(account, RebalanceTrigger.Assign, PortfolioCaller.ProposerOf(currentUser), publicId: null, token);
        }, cancellationToken);

        return RebalanceProposals.Answer(rebalance!);
    }

    /// <summary>R4, R5: whether <paramref name="account"/> may be assigned a portfolio as it is now.</summary>
    private async Task EnsureTakesAPortfolioAsync(Account account, CancellationToken cancellationToken)
    {
        // Custody modes R14: a Custodial account is always Brokerage (R3), so the custody mode replaces the type test.
        if (account.Status != AccountStatus.Open || account.CustodyMode != CustodyMode.Custodial)
        {
            throw NotEligible("Only an open Custodial account can be assigned a portfolio.");
        }

        // Managed-funds R31.
        if (account.IsFundAccount)
        {
            throw NotEligible(ProposeRebalance.FundAccountMessage);
        }

        // Account closure R13: a closing account is not assigned a portfolio.
        if (await AccountClosing.IsClosingAsync(db, account.Id, cancellationToken))
        {
            throw NotEligible("Only an open Custodial account that is not being closed can be assigned a portfolio.");
        }

        // Rebalances R23: an assignment is not replaced while its rebalance is in progress.
        if (await proposals.OpenAsync(account.Id, cancellationToken) is { IsInProgress: true })
        {
            throw new RebalanceException("rebalance_in_progress", ProposeRebalance.InProgressMessage);
        }

        // Orders R49: a person's live order and an assignment never share an account, so a rebalance never plans
        // around a reservation it did not make.
        if (await Orders.OrderReservations.HasLiveOrderAsync(db, account.Id, cancellationToken))
        {
            throw NotEligible("Cancel the account's open orders before assigning a portfolio.");
        }

        // Fund-dealing R36: a rebalance would try to sell units, which no order can sell.
        if (await DealingReservations.HasUnitsOrApplicationAsync(db, account.Id, cancellationToken))
        {
            throw NotEligible("An account that holds units of a managed fund cannot follow a portfolio.");
        }

        // In-kind-transfers R24: a transfer changes holdings outside the model, so the two never share an account.
        if (await InKindTransfers.InKindTransferRules.HasOpenTransferAsync(db, account.Id, cancellationToken))
        {
            throw NotEligible("Complete or cancel the account's open transfers of securities before assigning a portfolio.");
        }
    }

    private static RebalanceException NotEligible(string message) => new("account_not_eligible", message);

    /// <summary>Advice-assignments R6 to R8, R13: the line the assignment starts with, or null for none. A recommendation that
    /// cannot be named is 400, and so is an assignment the gate of the Tenant refuses.</summary>
    private async Task<AdviceLinkEntry?> AdviceAsync(
        AssignPortfolioCommand request, Account account, Portfolio portfolio, DateTimeOffset now, CancellationToken cancellationToken)
    {
        AdviceLinkReader.Linked? named = null;
        if (request.RecommendationId is { } recommendationId)
        {
            await db.LockTenantAsync(account.TenantId, cancellationToken);
            named = await AdviceLinkReader.NamedAsync(db, account, recommendationId, cancellationToken);
        }

        var settings = await db.Tenants
            .Where(row => row.Id == account.TenantId)
            .Select(row => AdviceSettings.Create(row.AssignmentNeedsAdvice, row.AdviceMonths))
            .SingleAsync(cancellationToken);
        if (AdviceGate.Check(settings, named?.State, portfolio.Id, DateOnly.FromDateTime(now.UtcDateTime)) is { } failure)
        {
            throw new AdviceRequiredException(failure, settings.AdviceMonths);
        }

        return named is null && AssignmentAdviceLink.Normalise(request.AdviceNote) is null
            ? null
            : new AdviceLinkEntry(
                named?.Id, request.AdviceNote, new AdvicePerson(currentUser.Person!.Id, currentUser.Person.Name));
    }
}

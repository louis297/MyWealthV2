using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Portfolios.Commands.SetPortfolioPurpose;

/// <summary>
/// Portfolio-purpose R17, R19: <c>PUT /portfolios/{id}/purpose</c> replaces the description, the objective and the suited
/// profiles. All three are required: the texts may be <c>null</c> and <c>suitedProfiles</c> may be empty. The weights do not
/// change, so nothing is proposed.
/// </summary>
[Authorize(Policy = Policies.PortfoliosManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SetPortfolioPurposeCommand : IRequest
{
    private string? _description;
    private string? _objective;

    [JsonIgnore]
    public Guid Id { get; set; }

    public string? Description
    {
        get => _description;
        init
        {
            _description = value;
            DescriptionSent = true;
        }
    }

    /// <summary>True when the body carried <c>description</c>, a text or <c>null</c>.</summary>
    [JsonIgnore]
    public bool DescriptionSent { get; private init; }

    public string? Objective
    {
        get => _objective;
        init
        {
            _objective = value;
            ObjectiveSent = true;
        }
    }

    /// <summary>True when the body carried <c>objective</c>, a text or <c>null</c>.</summary>
    [JsonIgnore]
    public bool ObjectiveSent { get; private init; }

    public List<string?>? SuitedProfiles { get; init; }

    public string? RowVersion { get; init; }
}

public class SetPortfolioPurposeCommandValidator : AbstractValidator<SetPortfolioPurposeCommand>
{
    public SetPortfolioPurposeCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.Description)
            .Must((command, _) => command.DescriptionSent)
            .WithMessage("Description is required; send null for none.");
        RuleFor(command => command.Objective)
            .Must((command, _) => command.ObjectiveSent)
            .WithMessage("Objective is required; send null for none.");
        RuleFor(command => command.SuitedProfiles)
            .NotNull()
            .WithMessage("SuitedProfiles is required; send an empty list for none.");
        RuleFor(command => command).Custom((command, context) =>
        {
            foreach (var refusal in Portfolio.PurposeRefusals(command.Description, command.Objective, command.SuitedProfiles ?? []))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

public class SetPortfolioPurposeCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<SetPortfolioPurposeCommand>
{
    public async Task Handle(SetPortfolioPurposeCommand request, CancellationToken cancellationToken)
    {
        var query = db.Portfolios.Include(row => row.SuitedProfiles).Where(row => row.PublicId == request.Id);
        if (currentUser.Role != UserRole.SystemAdmin)
        {
            query = query.Where(row => row.TenantId == currentUser.TenantId);
        }

        var portfolio = await query.SingleOrDefaultAsync(cancellationToken)
                        ?? throw new NotFoundException("Portfolio", request.Id);
        await PortfolioBook.EnsureNotSharedAsync(db, currentUser, portfolio.Id, cancellationToken);
        if (!string.Equals(Convert.ToBase64String(portfolio.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        // R14: the list of the portfolio's Tenant, for a SystemAdmin too.
        var profiles = await PortfolioPurposeProfiles.OfTheListAsync(
            db, portfolio.TenantId, request.SuitedProfiles!, cancellationToken);
        var before = portfolio.SuitedProfiles.ToList();
        portfolio.StatePurpose(
            request.Description, request.Objective, profiles, time.GetUtcNow(), PortfolioCaller.AuthorOf(currentUser));
        db.PortfolioSuitedProfiles.RemoveRange(before.Except(portfolio.SuitedProfiles));

        // The portfolio row is always written, so its rowVersion moves even when only a name changed.
        db.MarkModified(portfolio);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }
}

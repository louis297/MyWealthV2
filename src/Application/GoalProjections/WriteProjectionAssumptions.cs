using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>
/// Goal-projections R1, R6, R7, R9: <c>PUT /tenants/{tenantId}/projection-assumptions</c>, the whole document. It becomes a new
/// version and is the current one at once. A field the spec does not name is refused.
/// </summary>
[Authorize(Policy = Policies.TenantsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WriteProjectionAssumptionsCommand : IRequest
{
    // Not public, so that a body that names it is refused.
    internal Guid TenantId { get; private set; }

    /// <summary>R9: the number of the current version as the caller read it.</summary>
    public int? Replaces { get; init; }

    public string? Basis { get; init; }

    public decimal? InflationPercent { get; init; }

    public decimal? ContributionGrowthPercent { get; init; }

    public decimal? SpendingReturnPercent { get; init; }

    public List<ProfileReturnBody?>? Returns { get; init; }

    /// <summary>Takes the Tenant from the route.</summary>
    public WriteProjectionAssumptionsCommand For(Guid tenantId)
    {
        TenantId = tenantId;
        return this;
    }

    public override string ToString() =>
        $"{nameof(WriteProjectionAssumptionsCommand)} {{ TenantId = {TenantId}, Replaces = {Replaces} }}";

    internal ProjectionAssumptionsContent Content() => new(
        Basis,
        InflationPercent,
        ContributionGrowthPercent,
        SpendingReturnPercent,
        (Returns ?? []).Select(row => new ProfileReturnEntry(row?.Profile, row?.Percent)).ToList());
}

/// <summary>Goal-projections R7: the return of a risk profile as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ProfileReturnBody
{
    public string? Profile { get; init; }

    public decimal? Percent { get; init; }
}

public class WriteProjectionAssumptionsCommandValidator : AbstractValidator<WriteProjectionAssumptionsCommand>
{
    public const string ReplacesMessage = "Replaces is required; send the number of the current version.";

    public WriteProjectionAssumptionsCommandValidator()
    {
        RuleFor(command => command).Custom((command, context) =>
        {
            // The names of the returns wait for the firm's list, which the handler reads.
            foreach (var refusal in command.Content().Refusals())
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }

            if (command.Replaces is null)
            {
                context.AddFailure(nameof(command.Replaces), ReplacesMessage);
            }
        });
    }
}

public class WriteProjectionAssumptionsCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<WriteProjectionAssumptionsCommand>
{
    public async Task Handle(WriteProjectionAssumptionsCommand request, CancellationToken cancellationToken)
    {
        var tenant = await RiskQuestionnaireReader.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();

            // R9: the lock lets two writes, a write and a give, and a write and a new list of risk profiles run one after the
            // other.
            await db.LockTenantAsync(tenant.Id, token);
            var current = await CurrentProjectionAssumptions.ForWriteAsync(db, tenant.Id, token);
            if (current.Number != request.Replaces)
            {
                throw new ConcurrencyException();
            }

            var content = request.Content();
            var profiles = await CurrentRiskProfiles.NamesAsync(db, tenant.Id, token);
            if (content.Refusals(profiles) is { Count: > 0 } refusals)
            {
                throw new Common.Exceptions.ValidationException(
                    refusals.Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)));
            }

            db.ProjectionAssumptionsVersions.Add(
                ProjectionAssumptionsVersion.Write(tenant.Id, current.Number + 1, content, profiles));
            await db.SaveChangesAsync(token);
        }, cancellationToken);
    }
}

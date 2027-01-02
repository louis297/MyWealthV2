using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R18: a person has a held quarter applied as it was worked out. The next run applies it.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class ReleaseFundTaxQuarterCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The quarter from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid QuarterId { get; set; }

    public string? Reason { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class ReleaseFundTaxQuarterCommandValidator : AbstractValidator<ReleaseFundTaxQuarterCommand>
{
    public ReleaseFundTaxQuarterCommandValidator()
    {
        RuleFor(command => command.Reason)
            .Must(reason => reason?.Trim().Length is >= 1 and <= FundTaxQuarter.ReleaseReasonMaxLength)
            .WithMessage($"Reason must be 1 to {FundTaxQuarter.ReleaseReasonMaxLength} characters.");
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class ReleaseFundTaxQuarterCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ReleaseFundTaxQuarterCommand>
{
    public Task Handle(ReleaseFundTaxQuarterCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var quarter = await FundTaxQuarterWrites.FindAsync(db, fund, request.QuarterId, request.RowVersion, token);
            FundTaxQuarterWrites.Apply(() => quarter.Release(request.Reason!, FundChargeWrites.PersonId(currentUser), time.GetUtcNow()));
        }, cancellationToken, requireOpen: false);
}

/// <summary>What the two writes on a tax quarter share (R18, R29).</summary>
internal static class FundTaxQuarterWrites
{
    /// <summary>The tracked quarter of the fund, else 404; 409 when the caller read an older one.</summary>
    public static async Task<FundTaxQuarter> FindAsync(
        IApplicationDbContext db, ManagedFund fund, Guid quarterId, string? rowVersion, CancellationToken cancellationToken)
    {
        var quarter = await db.FundTaxQuarters
                          .SingleOrDefaultAsync(
                              row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PublicId == quarterId, cancellationToken)
                      ?? throw new NotFoundException("Fund tax quarter", quarterId);
        FundChargeWrites.EnsureCurrent(quarter.RowVersion, rowVersion);
        return quarter;
    }

    /// <summary>400 under the empty key for a step that the status refuses, and under the field of a value that is refused.</summary>
    public static void Apply(Action step) => Apply<object?>(() =>
    {
        step();
        return null;
    });

    public static T Apply<T>(Func<T> step)
    {
        try
        {
            return step();
        }
        catch (FundTaxQuarterStatusException exception)
        {
            throw ManagedFundRules.Error(string.Empty, exception.Message);
        }
        catch (FundTaxPaymentFieldException exception)
        {
            throw ManagedFundRules.Error(exception.Field, exception.Message);
        }
    }
}

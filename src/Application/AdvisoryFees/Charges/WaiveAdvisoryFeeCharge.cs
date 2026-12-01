using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Exceptions;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.AdvisoryFees.Charges;

/// <summary>Advisory-fee-collection R22: a TenantAdmin gives up all that is unpaid of one advisory fee charge, with a
/// note. No Transaction: the unpaid fee was never in the ledger.</summary>
[Authorize(Policy = Policies.AdvisoryFeeChargesWaive)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class WaiveAdvisoryFeeChargeCommand : IRequest
{
    [JsonIgnore]
    public Guid AccountId { get; set; }

    [JsonIgnore]
    public Guid Id { get; set; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public JsonElement? TenantId { get; init; }
}

public class WaiveAdvisoryFeeChargeCommandValidator : AbstractValidator<WaiveAdvisoryFeeChargeCommand>
{
    public WaiveAdvisoryFeeChargeCommandValidator()
    {
        RuleFor(command => command.Note)
            .Must(note => !string.IsNullOrWhiteSpace(note) && note.Trim().Length <= 500)
            .WithMessage("Note is required and at most 500 characters.");
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.TenantId)
            .Must(tenantId => tenantId is null)
            .WithMessage("TenantId cannot be set.");
    }
}

public class WaiveAdvisoryFeeChargeCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<WaiveAdvisoryFeeChargeCommand>
{
    public async Task Handle(WaiveAdvisoryFeeChargeCommand request, CancellationToken cancellationToken)
    {
        // R1: the Account in the caller's scope; another Tenant's Account is 404.
        var account = await ValuationAccounts.FindAsync(db, currentUser, request.AccountId, cancellationToken);
        var personId = currentUser.Person?.Id ?? throw new ForbiddenAccessException();
        await db.ExecuteInTransactionAsync(async token =>
        {
            // R22: under the Account lock, as a posting, so a run that collects meanwhile makes the row version stale.
            await db.LockAccountAsync(account.Id, token);
            var charge = await db.AdvisoryFeeCharges
                             .SingleOrDefaultAsync(row => row.PublicId == request.Id && row.AccountId == account.Id, token)
                         ?? throw new NotFoundException("AdvisoryFeeCharge", request.Id);
            if (!string.Equals(Convert.ToBase64String(charge.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
            {
                throw new ConcurrencyException();
            }

            try
            {
                charge.Waive(personId, request.Note!, time.GetUtcNow());
            }
            catch (DomainException exception)
            {
                throw new ValidationException([new ValidationFailure(string.Empty, exception.Message)]);
            }

            try
            {
                await db.SaveChangesAsync(token);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConcurrencyException();
            }
        }, cancellationToken);
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Orders.Commands;
using MyWealthV2.Domain.Exceptions;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R11: cancels an instruction that waits, before its cut-off.</summary>
[Authorize(Policy = Policies.DealingInstructionsPlace)]
public sealed class CancelDealingInstructionCommand : IRequest
{
    /// <summary>The instruction from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }

    /// <summary>Refused when present (R1).</summary>
    public JsonElement? TenantId { get; init; }
}

public class CancelDealingInstructionCommandValidator : AbstractValidator<CancelDealingInstructionCommand>
{
    public CancelDealingInstructionCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.TenantId).Must(OrderBodyRules.IsAbsent).WithMessage("TenantId cannot be set.");
    }
}

public class CancelDealingInstructionCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<CancelDealingInstructionCommand>
{
    public async Task Handle(CancelDealingInstructionCommand request, CancellationToken cancellationToken)
    {
        // R1: an instruction outside scope, of another tenant, or missing is 404.
        var instruction = await DealingInstructionReader.WritableScope(db, currentUser)
                              .SingleOrDefaultAsync(row => row.PublicId == request.Id, cancellationToken)
                          ?? throw new NotFoundException("Dealing instruction", request.Id);
        if (!string.Equals(Convert.ToBase64String(instruction.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        try
        {
            instruction.Cancel(currentUser.Person?.Id ?? throw new ForbiddenAccessException(), time.GetUtcNow());
        }
        catch (DealingInstructionStatusException exception)
        {
            throw ManagedFundRules.Error(string.Empty, exception.Message);
        }

        try
        {
            // The row version guards the race with the dealing step and with a second cancel.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }
}

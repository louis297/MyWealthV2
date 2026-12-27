using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>Fund-pricing-errors R29: one person records that the firm paid a line by itself. The platform moves no money for it.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class RecordCompensationPaymentCommand : PricingErrorStepBody, IRequest
{
    /// <summary>The compensation line from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid LineId { get; set; }

    public DateOnly? PaidOn { get; init; }

    public string? Note { get; init; }
}

public class RecordCompensationPaymentCommandValidator : PricingErrorStepBodyValidator<RecordCompensationPaymentCommand>
{
    public RecordCompensationPaymentCommandValidator()
    {
        RuleFor(command => command.PaidOn).NotNull();
        RuleFor(command => command.Note)
            .Must(note => note?.Trim().Length is >= 1 and <= PricingErrorCompensationLine.PaidOutsideNoteMaxLength)
            .WithMessage($"Note must be 1 to {PricingErrorCompensationLine.PaidOutsideNoteMaxLength} characters.");
    }
}

public class RecordCompensationPaymentCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<RecordCompensationPaymentCommand>
{
    public Task Handle(RecordCompensationPaymentCommand request, CancellationToken cancellationToken) =>
        PricingErrorWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var error = await PricingErrorWrites.FindAsync(db.PricingErrors, fund, request.ErrorId, token);
            var line = await db.PricingErrorCompensationLines.Include(row => row.PricingError)
                           .SingleOrDefaultAsync(row => row.PricingErrorId == error.Id && row.PublicId == request.LineId, token)
                       ?? throw new NotFoundException("Compensation line", request.LineId);
            FundChargeWrites.EnsureCurrent(line.RowVersion, request.RowVersion);
            var now = time.GetUtcNow();
            PricingErrorWrites.Apply(() => line.RecordPaymentOutside(
                request.PaidOn!.Value, request.Note!, FundChargeWrites.PersonId(currentUser), FundExpenseRules.Day(now), now));
        }, cancellationToken, requireOpen: false);
}

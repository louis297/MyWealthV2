using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Broker;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Exceptions;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Orders.Commands;

/// <summary>Broken-trade-retry R5: a TenantAdmin has a break held with <c>PeriodClosed</c> tried again after a
/// reopening that takes the fill out of the closed period.</summary>
[Authorize(Policy = Policies.TransactionsAdjust)]
public sealed class RetryBrokenFillCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    [JsonIgnore]
    public Guid FillId { get; set; }

    public string? RowVersion { get; init; }

    public JsonElement? TenantId { get; init; }
}

public class RetryBrokenFillCommandValidator : AbstractValidator<RetryBrokenFillCommand>
{
    public RetryBrokenFillCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.TenantId).Must(OrderBodyRules.IsAbsent).WithMessage("TenantId cannot be set.");
    }
}

public class RetryBrokenFillCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog currencies,
    PostOrderFills poster) : IRequestHandler<RetryBrokenFillCommand>
{
    public async Task Handle(RetryBrokenFillCommand request, CancellationToken cancellationToken)
    {
        // R1: the order in the caller's scope, of the caller's tenant; else 404, as for the fill.
        var located = await OrderReader.WritableScope(db, currentUser).AsNoTracking()
                          .Where(row => row.PublicId == request.Id)
                          .Select(row => new { row.Id, row.AccountId })
                          .SingleOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException("Order", request.Id);
        var person = currentUser.Person?.Id ?? throw new ForbiddenAccessException();

        try
        {
            // R5: one database transaction with the Account row locked, as the flow of a break.
            await db.ExecuteInTransactionAsync(async token =>
            {
                await db.LockAccountAsync(located.AccountId, token);
                var order = await db.Orders.IgnoreQueryFilters().Include(row => row.Fills)
                    .SingleAsync(row => row.Id == located.Id, token);
                var fill = order.Fills.SingleOrDefault(row => row.PublicId == request.FillId)
                           ?? throw new NotFoundException("OrderFill", request.FillId);
                if (!string.Equals(Convert.ToBase64String(order.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
                {
                    throw new ConcurrencyException();
                }

                var fees = await OrderFees.OfAsync(db, currencies, order, token);
                await poster.RetryBreakAsync(order, fill, fees, person, token);
                db.MarkModified(order);
                await db.SaveChangesAsync(token);
            }, cancellationToken);
        }
        catch (OrderStatusException exception)
        {
            throw new ValidationException([new ValidationFailure("Status", exception.Message)]);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }
}

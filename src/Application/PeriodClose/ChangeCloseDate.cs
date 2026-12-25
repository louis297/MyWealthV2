using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.PeriodClose;

/// <summary>
/// Period-close R1, R7–R12: a TenantAdmin moves the close date of their Tenant forward (a close) or back (a
/// reopening). <c>closedThrough</c> is the raw body value, so that a missing field can be told from <c>null</c>.
/// </summary>
[Authorize(Policy = Policies.PeriodCloseManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ChangeCloseDateCommand : IRequest<CreatedIdDto>
{
    public const string NotADateMessage = "closedThrough must be a date (yyyy-MM-dd) or null.";

    public JsonElement ClosedThrough { get; init; }

    public string? Note { get; init; }

    public JsonElement? TenantId { get; init; }

    /// <summary>Whether <paramref name="value"/> is present: a date <c>yyyy-MM-dd</c> or JSON <c>null</c>.</summary>
    internal static bool TryRead(JsonElement value, out DateOnly? closedThrough)
    {
        closedThrough = null;
        switch (value.ValueKind)
        {
            case JsonValueKind.Null:
                return true;
            case JsonValueKind.String when DateOnly.TryParseExact(
                value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day):
                closedThrough = day;
                return true;
            default:
                return false;
        }
    }
}

/// <summary>R1, R8: <c>closedThrough</c> is a date or <c>null</c> and must be sent; the Tenant is the caller's.</summary>
public class ChangeCloseDateCommandValidator : AbstractValidator<ChangeCloseDateCommand>
{
    public ChangeCloseDateCommandValidator()
    {
        RuleFor(command => command.ClosedThrough)
            .Must(value => ChangeCloseDateCommand.TryRead(value, out _))
            .WithMessage(ChangeCloseDateCommand.NotADateMessage);
        RuleFor(command => command.TenantId)
            .Must(tenantId => tenantId is null)
            .WithMessage("TenantId cannot be set; the tenant is the caller's.");
    }
}

/// <summary>
/// R7–R12, closed-day-valuations R15, R16 and fund-units R39: reads the clock once and, under an exclusive lock on the Tenant row,
/// reads the stored-through date, changes the date and adds its record in one database transaction. Two changes at
/// once run one after the other, each judged against the date it finds.
/// </summary>
public class ChangeCloseDateCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ChangeCloseDateCommand, CreatedIdDto>
{
    public async Task<CreatedIdDto> Handle(ChangeCloseDateCommand request, CancellationToken cancellationToken)
    {
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var person = currentUser.Person?.Id ?? throw new ForbiddenAccessException();
        ChangeCloseDateCommand.TryRead(request.ClosedThrough, out var closedThrough);

        CloseDateChange? change = null;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();
            await db.LockTenantAsync(tenantId, token);
            var tenant = await db.Tenants.SingleAsync(row => row.Id == tenantId, token);

            // Closed-day valuations R15, R16: read under the exclusive lock, so no day after the new date is stored
            // while this change decides; a store holds the shared lock on the Tenant row until it commits.
            var storedThrough = await db.Accounts.IgnoreQueryFilters()
                .Where(account => account.TenantId == tenantId && account.CustodyMode == CustodyMode.External)
                .MaxAsync(account => account.ValuedThrough, token);

            // Fund-units R39: a price that is settled after this read only moves the bound forward.
            var units = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                .Where(fund => fund.TenantId == tenantId && fund.LaunchPrice != null)
                .ToListAsync(token);
            var unsettled = units.OrderBy(fund => fund.NextDayToPrice).ThenBy(fund => fund.Id)
                .Select(fund => new UnsettledUnitPrice(fund.Name, fund.NextDayToPrice))
                .FirstOrDefault();
            var now = time.GetUtcNow();
            try
            {
                change = tenant.ChangeCloseDate(
                    closedThrough, request.Note, ValuationRules.LastFinalDay(LedgerDay.Of(now)), storedThrough, person, now, unsettled);
            }
            catch (CloseDateChangeException exception)
            {
                throw new ValidationException([new ValidationFailure(exception.Field, exception.Message)]);
            }

            db.CloseDateChanges.Add(change);
            await db.SaveChangesAsync(token);
        }, cancellationToken);

        return new CreatedIdDto(change!.PublicId);
    }
}

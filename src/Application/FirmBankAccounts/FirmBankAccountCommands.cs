using System.Text.Json.Serialization;
using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FirmBankAccounts;

/// <summary>Fund-charges R22: a new bank account of the firm itself, active. The managed funds of the Tenant pay their
/// charges into it.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class CreateFirmBankAccountCommand : IRequest<Guid>
{
    /// <summary>The tenant from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid RouteTenantId { get; set; }

    public string? Currency { get; init; }

    public string? BankName { get; init; }

    public string? AccountName { get; init; }

    public string? AccountNumber { get; init; }

    /// <summary>Refused when present.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>Refused when present.</summary>
    public Guid? Id { get; init; }

    /// <summary>Refused when present.</summary>
    public bool? IsActive { get; init; }
}

public class CreateFirmBankAccountCommandValidator : AbstractValidator<CreateFirmBankAccountCommand>
{
    public CreateFirmBankAccountCommandValidator()
    {
        RuleFor(command => command.Currency).NotEmpty();
        RuleFor(command => command.BankName)
            .Must(value => value?.Trim().Length is >= 1 and <= ClientMoneyAccount.BankNameMaxLength)
            .WithMessage($"Bank name must be 1 to {ClientMoneyAccount.BankNameMaxLength} characters.");
        RuleFor(command => command.AccountName)
            .Must(value => value?.Trim().Length is >= 1 and <= ClientMoneyAccount.AccountNameMaxLength)
            .WithMessage($"Account name must be 1 to {ClientMoneyAccount.AccountNameMaxLength} characters.");
        RuleFor(command => command.AccountNumber)
            .Must(ClientMoneyAccount.IsValidAccountNumber)
            .WithMessage(
                $"Account number must be 1 to {ClientMoneyAccount.AccountNumberMaxLength} letters, digits, spaces and hyphens, with no two spaces in a row.");
        RuleFor(command => command.TenantId).Null().WithMessage("TenantId cannot be set.");
        RuleFor(command => command.Id).Null().WithMessage("Id cannot be set.");
        RuleFor(command => command.IsActive).Null().WithMessage("IsActive cannot be set.");
    }
}

public class CreateFirmBankAccountCommandHandler(IApplicationDbContext db, ICurrencyCatalog catalog)
    : IRequestHandler<CreateFirmBankAccountCommand, Guid>
{
    public async Task<Guid> Handle(CreateFirmBankAccountCommand request, CancellationToken cancellationToken)
    {
        var tenant = await ClientMoneyAccountLookup.TenantAsync(db, request.RouteTenantId, cancellationToken);
        if (!tenant.IsActive)
        {
            throw new TargetDisabledException("tenant", tenant.PublicId, "Tenant is disabled",
                "Cannot add a firm bank account while the tenant is disabled. Enable the tenant first.");
        }

        var currency = catalog.TryGet(request.Currency!);
        if (currency is null || !currency.IsActive)
        {
            throw ManagedFundRules.Error(nameof(FirmBankAccount.Currency), "Currency must be an enabled catalog code.");
        }

        var accountNumber = request.AccountNumber!.Trim();
        await FirmBankAccountRules.EnsureCanBeActiveAsync(db, tenant.Id, currency.Code, accountNumber, exceptId: null, cancellationToken);
        var row = FirmBankAccount.Create(tenant.Id, currency, request.BankName!, request.AccountName!, accountNumber);
        db.FirmBankAccounts.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row.PublicId;
    }
}

/// <summary>Fund-charges R22: disables a firm bank account. Always allowed.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class DisableFirmBankAccountCommand : IRequest
{
    [JsonIgnore]
    public Guid TenantId { get; set; }

    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class DisableFirmBankAccountCommandValidator : AbstractValidator<DisableFirmBankAccountCommand>
{
    public DisableFirmBankAccountCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class DisableFirmBankAccountCommandHandler(IApplicationDbContext db) : IRequestHandler<DisableFirmBankAccountCommand>
{
    public async Task Handle(DisableFirmBankAccountCommand request, CancellationToken cancellationToken)
    {
        var row = await FirmBankAccountRules.FindAsync(db, request.TenantId, request.Id, cancellationToken);
        FirmBankAccountRules.EnsureCurrent(row, request.RowVersion);
        if (row.IsActive)
        {
            row.Disable();
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}

/// <summary>Fund-charges R22: enables a firm bank account again, after the checks of a new one.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public class EnableFirmBankAccountCommand : IRequest
{
    [JsonIgnore]
    public Guid TenantId { get; set; }

    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class EnableFirmBankAccountCommandValidator : AbstractValidator<EnableFirmBankAccountCommand>
{
    public EnableFirmBankAccountCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class EnableFirmBankAccountCommandHandler(IApplicationDbContext db) : IRequestHandler<EnableFirmBankAccountCommand>
{
    public async Task Handle(EnableFirmBankAccountCommand request, CancellationToken cancellationToken)
    {
        var row = await FirmBankAccountRules.FindAsync(db, request.TenantId, request.Id, cancellationToken);
        FirmBankAccountRules.EnsureCurrent(row, request.RowVersion);
        if (!row.IsActive)
        {
            await FirmBankAccountRules.EnsureCanBeActiveAsync(db, row.TenantId, row.Currency, row.AccountNumber, row.Id, cancellationToken);
            row.Enable();
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}

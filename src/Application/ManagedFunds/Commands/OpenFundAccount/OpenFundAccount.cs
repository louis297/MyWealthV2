using System.Text.Json.Serialization;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ManagedFunds.Commands.OpenFundAccount;

/// <summary>Managed funds R11, R12: opens the account of a fund in one currency.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class OpenFundAccountCommand : IRequest<Guid>
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public string? Currency { get; init; }

    /// <summary>Left out, it is the fund's name, a space and the currency code.</summary>
    public string? Name { get; init; }

    /// <summary>Refused when present: the fund's Tenant.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>Refused when present: a fund account has no Customer (R10).</summary>
    public Guid? CustomerId { get; init; }

    /// <summary>Refused when present (R11).</summary>
    public string? Type { get; init; }

    /// <summary>Refused when present (R11).</summary>
    public string? CustodyMode { get; init; }

    /// <summary>Refused when present.</summary>
    public string? Status { get; init; }

    /// <summary>Refused when present.</summary>
    public bool? IsActive { get; init; }

    /// <summary>Refused when present: the server draws the reference (client-money-accounts R16).</summary>
    public string? DepositReference { get; init; }
}

public class OpenFundAccountCommandValidator : AbstractValidator<OpenFundAccountCommand>
{
    public OpenFundAccountCommandValidator()
    {
        RuleFor(command => command.Currency).NotEmpty();
        RuleFor(command => command.Name)
            .Must(name => name is null || name.Trim().Length is >= 1 and <= Account.NameMaxLength)
            .WithMessage($"Name must be 1 to {Account.NameMaxLength} characters.");
        RuleFor(command => command.TenantId).Null().WithMessage("TenantId cannot be set.");
        RuleFor(command => command.CustomerId).Null().WithMessage("CustomerId cannot be set. A fund account has no customer.");
        RuleFor(command => command.Type).Null().WithMessage("Type cannot be set. A fund account is Brokerage.");
        RuleFor(command => command.CustodyMode).Null().WithMessage("CustodyMode cannot be set. A fund account is Custodial.");
        RuleFor(command => command.Status).Null().WithMessage("Status cannot be set.");
        RuleFor(command => command.IsActive).Null().WithMessage("IsActive cannot be set.");
        RuleFor(command => command.DepositReference).Null().WithMessage("DepositReference cannot be set. The server draws it.");
    }
}

public class OpenFundAccountCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    ICurrencyCatalog catalog,
    IDepositReferenceSource depositReferences)
    : IRequestHandler<OpenFundAccountCommand, Guid>
{
    public async Task<Guid> Handle(OpenFundAccountCommand request, CancellationToken cancellationToken)
    {
        var fundId = (await ManagedFundRules.FindOwnAsync(db, currentUser, request.FundId, cancellationToken)).Id;
        Account? account = null;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();
            var fund = await ManagedFundRules.LockAsync(db, fundId, token);
            account = await OpenAsync(fund, request, token);
        }, cancellationToken);
        return account!.PublicId;
    }

    /// <summary>The checks of R12, in their order.</summary>
    private async Task<Account> OpenAsync(ManagedFund fund, OpenFundAccountCommand request, CancellationToken cancellationToken)
    {
        ManagedFundRules.Apply(fund.EnsureOpen);
        var currency = catalog.TryGet(request.Currency!);
        if (currency is null || !currency.IsActive)
        {
            throw Error(nameof(OpenFundAccountCommand.Currency), "Currency must be an enabled catalog code.");
        }

        if (await db.Accounts.AsNoTracking().AnyAsync(
                row => row.ManagedFundId == fund.Id && row.Currency == currency.Code, cancellationToken))
        {
            throw Error(nameof(OpenFundAccountCommand.Currency), $"The fund already has an account in {currency.Code}.");
        }

        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == fund.TenantId, cancellationToken);
        if (!tenant.Allows(CustodyMode.Custodial))
        {
            throw Error(nameof(OpenFundAccountCommand.CustodyMode), $"The tenant does not allow {CustodyMode.Custodial} accounts.");
        }

        if (await PoolAccounts.BankAccountAsync(db, new CustodyPool(fund.TenantId, fund.Id), currency.Code, cancellationToken) is null)
        {
            throw Error(
                nameof(OpenFundAccountCommand.Currency),
                $"The fund has no active bank account in {currency.Code}, so a fund account cannot be opened in {currency.Code}.");
        }

        var name = request.Name ?? DefaultName(fund.Name, currency.Code);
        return await DepositReferenceDraw.SaveNewAsync(
            db, depositReferences,
            reference => Account.CreateForFund(fund.TenantId, fund.Id, name, currency, reference),
            cancellationToken);
    }

    private static string DefaultName(string fundName, string currency)
    {
        var name = $"{fundName} {currency}";
        return name.Length <= Account.NameMaxLength ? name : name[..Account.NameMaxLength];
    }

    private static ValidationException Error(string field, string message) => ManagedFundRules.Error(field, message);
}

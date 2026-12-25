using FluentValidation;
using MyWealthV2.Application.ManagedFunds.Commands.ChangeManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.CloseManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.OpenFundAccount;
using MyWealthV2.Application.ManagedFunds.Commands.OpenManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.ReopenManagedFund;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.ManagedFunds;

/// <summary>Managed funds R4 to R7 (docs/features/managed-funds.md §8.2): each 400 of a body, at its field.</summary>
public class ManagedFundValidatorTests
{
    private static readonly DateOnly Day = new(2027, 2, 1);

    [Test]
    public void Open_WithTheFields_IsValid() =>
        Failures(new OpenManagedFundCommandValidator(), new OpenManagedFundCommand
        {
            Name = new string('n', 200), BaseCurrency = "NZD", StartDate = Day, SupervisorName = " ", CustodianName = new string('c', 200)
        }).ShouldBeEmpty();

    [Test]
    public void Open_WithNothing_NamesTheThreeRequiredFields() =>
        Failures(new OpenManagedFundCommandValidator(), new OpenManagedFundCommand())
            .Select(row => row.Field).ShouldBe(["Name", "BaseCurrency", "StartDate"], ignoreOrder: true);

    [Test]
    public void Open_WithTextsThatAreTooLong_IsRefused() =>
        Failures(new OpenManagedFundCommandValidator(), new OpenManagedFundCommand
        {
            Name = new string('n', 201), BaseCurrency = "NZD", StartDate = Day, SupervisorName = new string('s', 201),
            CustodianName = new string('c', 201)
        }).ShouldBe([
            ("Name", "Name must be 1 to 200 characters."),
            ("SupervisorName", "Supervisor name must be 1 to 200 characters."),
            ("CustodianName", "Custodian name must be 1 to 200 characters.")
        ], ignoreOrder: true);

    [Test]
    public void Open_WithAFieldTheServerSets_IsRefused() =>
        Failures(new OpenManagedFundCommandValidator(), new OpenManagedFundCommand
        {
            Name = "Fund", BaseCurrency = "NZD", StartDate = Day, TenantId = Guid.NewGuid(), Id = Guid.NewGuid(), Status = "Open", IsActive = true
        }).ShouldBe([
            ("TenantId", "TenantId cannot be set."), ("Id", "Id cannot be set."), ("Status", "Status cannot be set."),
            ("IsActive", "IsActive cannot be set.")
        ], ignoreOrder: true);

    [Test]
    public void OpenAccount_WithACurrency_AndWithOrWithoutAName_IsValid()
    {
        Failures(new OpenFundAccountCommandValidator(), new OpenFundAccountCommand { Currency = "USD" }).ShouldBeEmpty();
        Failures(new OpenFundAccountCommandValidator(), new OpenFundAccountCommand { Currency = "USD", Name = new string('n', 200) })
            .ShouldBeEmpty();
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void OpenAccount_WithoutACurrency_IsRefused(string? currency) =>
        Failures(new OpenFundAccountCommandValidator(), new OpenFundAccountCommand { Currency = currency })
            .Select(row => row.Field).ShouldBe(["Currency"]);

    [Test]
    public void OpenAccount_WithANameThatIsBlankOrTooLong_IsRefused()
    {
        foreach (var name in new[] { "  ", new string('n', 201) })
        {
            Failures(new OpenFundAccountCommandValidator(), new OpenFundAccountCommand { Currency = "USD", Name = name })
                .ShouldBe([("Name", "Name must be 1 to 200 characters.")]);
        }
    }

    [Test]
    public void OpenAccount_WithAFieldTheServerSets_IsRefused() =>
        Failures(new OpenFundAccountCommandValidator(), new OpenFundAccountCommand
        {
            Currency = "USD", TenantId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), Type = "Bank", CustodyMode = "External", Status = "Open",
            IsActive = true, DepositReference = "K7M3Q9PXB"
        }).ShouldBe([
            ("TenantId", "TenantId cannot be set."), ("CustomerId", "CustomerId cannot be set. A fund account has no customer."),
            ("Type", "Type cannot be set. A fund account is Brokerage."),
            ("CustodyMode", "CustodyMode cannot be set. A fund account is Custodial."), ("Status", "Status cannot be set."),
            ("IsActive", "IsActive cannot be set."), ("DepositReference", "DepositReference cannot be set. The server draws it.")
        ], ignoreOrder: true);

    [Test]
    public void Change_WithNothing_NamesTheRequiredFields() =>
        Failures(new ChangeManagedFundCommandValidator(), new ChangeManagedFundCommand())
            .Select(row => row.Field).ShouldBe(["Name", "StartDate", "RowVersion"], ignoreOrder: true);

    [Test]
    public void Change_WithTheBaseCurrency_IsRefused() =>
        Failures(new ChangeManagedFundCommandValidator(), new ChangeManagedFundCommand
        {
            Name = "Fund", StartDate = Day, RowVersion = "AAAAAAAAB9E=", BaseCurrency = "NZD"
        }).ShouldBe([("BaseCurrency", "Base currency cannot change.")]);

    [Test]
    public void CloseAndReopen_NeedARowVersion()
    {
        Failures(new CloseManagedFundCommandValidator(), new CloseManagedFundCommand()).Select(row => row.Field).ShouldBe(["RowVersion"]);
        Failures(new ReopenManagedFundCommandValidator(), new ReopenManagedFundCommand()).Select(row => row.Field).ShouldBe(["RowVersion"]);
    }

    private static (string Field, string Message)[] Failures<T>(AbstractValidator<T> validator, T command) =>
        [.. validator.Validate(command).Errors.Select(error => (error.PropertyName, error.ErrorMessage))];
}

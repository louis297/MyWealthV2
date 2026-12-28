using System.Text.Json;
using MyWealthV2.Application.Interest.TaxProfiles;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Interest;

/// <summary>Fund-tax-statements R6: the host logs a command with its text, so the text of the one that carries an IRD number
/// names the Customer only.</summary>
public class StoreCustomerIrdNumberCommandTests
{
    private const string Number = "35901981";

    [Test]
    public void TheCommand_PrintsTheCustomerOnly()
    {
        var customer = Guid.NewGuid();
        var command = JsonSerializer.Deserialize<StoreCustomerIrdNumberCommand>($$"""{ "irdNumber": "{{Number}}" }""", JsonSerializerOptions.Web)!;
        command.Path = customer;

        command.IrdNumber.ShouldBe(Number);
        $"{command}".ShouldContain(customer.ToString());
        $"{command}".ShouldNotContain(Number);
    }

    /// <summary>R5: what is no IRD number is refused, and the message does not say what was sent.</summary>
    [TestCase("136410133")]
    [TestCase("9125568")]
    [TestCase(null)]
    public void WhatIsNoNumber_IsRefused_WithoutSayingIt(string? number)
    {
        var result = new StoreCustomerIrdNumberCommandValidator().Validate(new StoreCustomerIrdNumberCommand { IrdNumber = number });

        result.Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ShouldBe([("IrdNumber", "IrdNumber is not a valid IRD number.")]);
    }
}

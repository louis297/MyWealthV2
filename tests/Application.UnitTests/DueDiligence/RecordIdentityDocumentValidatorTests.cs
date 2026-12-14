using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation.Results;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-evidence R8 to R12: the 400s of §8.2 for a document, each at its field, none with the value
/// sent.</summary>
public class RecordIdentityDocumentValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 1, 30, 0, TimeSpan.Zero);

    [Test]
    public void ACertifiedCopyOfADriverLicence_IsValid()
    {
        Validate(Body()).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("passport")]
    [TestCase("0")]
    [TestCase("ResidencePermit")]
    public void AnUnknownType_IsRefused_AtType(string? type)
    {
        var body = Body();
        body["type"] = type;

        Errors(body).ShouldBe([("Type", "Type must be one of the document types.")]);
    }

    [Test]
    public void ARequiredFieldThatIsMissing_IsRefused_AtItsField()
    {
        var body = Body();
        body["issuingCountry"] = null;
        body["number"] = "  ";
        body["expiryDate"] = null;

        Errors(body).Select(error => error.Field).ShouldBe(["IssuingCountry", "Number", "ExpiryDate"]);
    }

    [Test]
    public void Other_NeedsADescription()
    {
        var body = Body();
        body["type"] = "Other";

        Errors(body).ShouldBe([("Description", "Description is required for the type Other.")]);
    }

    [Test]
    public void ABankDocumentWithANumber_IsRefused_AtNumber_WithoutTheNumber()
    {
        var body = Body();
        body["type"] = "BankDocument";

        var errors = Errors(body);

        errors.ShouldBe([("Number", "A bank document takes no number.")]);
        errors.ShouldAllBe(error => !error.Message.Contains("DX123456"));
    }

    [Test]
    public void ANumberOf51Characters_IsRefused_WithoutTheNumber()
    {
        var body = Body();
        var number = "LM" + new string('7', 49);
        body["number"] = number;

        var errors = Errors(body);

        errors.ShouldBe([("Number", "Number must be at most 50 characters.")]);
        errors.ShouldAllBe(error => !error.Message.Contains("777"));
    }

    [Test]
    public void ACountryNotInTheList_IsRefused_AtIssuingCountry()
    {
        var body = Body();
        body["issuingCountry"] = "XX";

        Errors(body).ShouldBe([("IssuingCountry", "IssuingCountry must be a country code of the list.")]);
    }

    [TestCase("issueDate", "2026-13-01", "IssueDate")]
    [TestCase("issueDate", "17/03/2022", "IssueDate")]
    [TestCase("issueDate", "2026-12-18", "IssueDate")]
    [TestCase("expiryDate", "tomorrow", "ExpiryDate")]
    [TestCase("expiryDate", "2201-01-01", "ExpiryDate")]
    [TestCase("expiryDate", "2021-09-09", "ExpiryDate")]
    public void ADateThatIsNoDay_OrOutOfItsRange_IsRefused_AtItsField(string field, string value, string key)
    {
        var body = Body();
        body[field] = value;

        var errors = Errors(body);

        errors.Select(error => error.Field).ShouldBe([key]);
        errors.ShouldAllBe(error => !error.Message.Contains(value));
    }

    [Test]
    public void TheDayAfterTodayInUtc_IsAnIssueDate()
    {
        var body = Body();
        body["issueDate"] = "2026-12-17";
        body["expiryDate"] = "2036-12-17";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [TestCase("certifierName", "CertifierName")]
    [TestCase("capacity", "Capacity")]
    [TestCase("certifiedOn", "CertifiedOn")]
    public void ACertificationWithAFieldMissing_IsRefused_AtThatField(string field, string key)
    {
        var body = Body();
        body["certification"]!.AsObject()[field] = null;

        Errors(body).Select(error => error.Field).ShouldBe([key]);
    }

    [Test]
    public void ACertifiedOnThatIsNoDay_IsRefused_AtCertifiedOn()
    {
        var body = Body();
        body["certification"]!.AsObject()["certifiedOn"] = "last week";

        Errors(body).Select(error => error.Field).ShouldBe(["CertifiedOn"]);
    }

    [Test]
    public void ABodyWithAFieldNoRuleNames_DoesNotRead()
    {
        var body = Body();
        body["nameOnDocument"] = "Jordan Lee";

        Should.Throw<JsonException>(() => body.Deserialize<RecordIdentityDocumentCommand>(JsonSerializerOptions.Web));
    }

    [Test]
    public void TheCommand_PrintsTheCustomerAndTheParty_AndNoValue()
    {
        var command = Body().Deserialize<RecordIdentityDocumentCommand>(JsonSerializerOptions.Web)!;
        command.CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        command.PartyId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var text = command.ToString();

        text.ShouldContain("11111111-1111-1111-1111-111111111111");
        text.ShouldContain("22222222-2222-2222-2222-222222222222");
        foreach (var value in new[] { "DX123456", "Alex Referee", "Justice", "2021-09-10", "NZ" })
        {
            text.ShouldNotContain(value);
        }
    }

    /// <summary>§8.1: a certified copy of a driver licence.</summary>
    [TestCase("InvestmentStatement")]
    [TestCase("IncomeDocument")]
    [TestCase("FinancialAccounts")]
    [TestCase("SaleAgreement")]
    [TestCase("EstateDocument")]
    [TestCase("ProfessionalLetter")]
    [TestCase("UtilityDocument")]
    public void ASupportingDocument_WithADescription_IsValid_AndWithANumber_IsRefused_AtNumber(string type)
    {
        var body = new JsonObject
        {
            ["type"] = type,
            ["description"] = "Statement of April 2026 showing the proceeds of the sale",
            ["issuingCountry"] = null,
            ["issueDate"] = "2026-04-30"
        };
        Validate(body).IsValid.ShouldBeTrue();

        body["number"] = "12-3456-7890123-00";
        Errors(body).ShouldBe([("Number", "A supporting document takes no number.")]);
    }

    [Test]
    public void ASupportingDocument_WithoutADescription_IsRefused_AtDescription()
    {
        var body = new JsonObject { ["type"] = "SaleAgreement", ["issuingCountry"] = "AU" };

        Errors(body).ShouldBe([("Description", "Description is required for a supporting document.")]);
    }

    private static JsonObject Body() => new()
    {
        ["type"] = "DriverLicence",
        ["description"] = null,
        ["issuingCountry"] = "NZ",
        ["number"] = "DX123456",
        ["issueDate"] = "2021-09-10",
        ["expiryDate"] = "2031-09-10",
        ["certification"] = new JsonObject
        {
            ["certifierName"] = "Alex Referee",
            ["capacity"] = "Justice of the peace",
            ["certifiedOn"] = "2026-11-28"
        }
    };

    private static (string Field, string Message)[] Errors(JsonObject body) =>
        Validate(body).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    private static ValidationResult Validate(JsonObject body)
    {
        var command = body.Deserialize<RecordIdentityDocumentCommand>(JsonSerializerOptions.Web)!;
        return new RecordIdentityDocumentCommandValidator(new FixedTime(Now)).Validate(command);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation.Results;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-evidence R23 to R25, R27; due-diligence-enhanced R23, R24: the 400s of §8.2 for a
/// verification and a withdrawal, each at its field, none with the value sent.</summary>
public class RecordIdentityVerificationValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 1, 33, 0, TimeSpan.Zero);

    [Test]
    public void AVerificationInPerson_IsValid()
    {
        Validate(Body()).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnElectronicCheck_IsValid()
    {
        var body = Body("Electronic");
        body["documents"] = new JsonArray();
        body["source"] = "Example Identity Service";
        body["sourceReference"] = "CHK-0000123";
        body["note"] = "Linked by a first payment.";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Name,Name")]
    [TestCase("address")]
    [TestCase("Name,Occupation")]
    [TestCase("name")]
    [TestCase("Name,DateOfBirth,Name")]
    public void VerifiesThatIsEmptyRepeatedOrUnknown_IsRefused_AtVerifies(string? verifies)
    {
        var body = Body();
        body["verifies"] = verifies is null
            ? null
            : new JsonArray(verifies.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(name => (JsonNode?)name).ToArray());

        Errors(body).ShouldBe([(
            "Verifies",
            "Verifies must name one or more of Name, DateOfBirth, Address, SourceOfWealth and SourceOfFunds, without a repeat.")]);
    }

    [TestCase("Address")]
    [TestCase("Name,Address")]
    [TestCase("Name,DateOfBirth,Address,SourceOfWealth,SourceOfFunds")]
    [TestCase("SourceOfFunds")]
    public void TheFiveNames_AreValid_WithANoteForASource(string verifies)
    {
        var body = Body();
        body["verifies"] = new JsonArray(verifies.Split(',').Select(name => (JsonNode?)name).ToArray());
        body["note"] = "The statement shows the proceeds arriving in the Customer's account.";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [TestCase("SourceOfWealth")]
    [TestCase("Address,SourceOfFunds")]
    public void ASourceWithoutANote_IsRefused_AtNote(string verifies)
    {
        var body = Body("CertifiedCopy");
        body["verifies"] = new JsonArray(verifies.Split(',').Select(name => (JsonNode?)name).ToArray());

        Errors(body).ShouldBe([("Note", "Note is required when a source of wealth or of funds is verified.")]);
    }

    [TestCase(null)]
    [TestCase("Video")]
    [TestCase("inPerson")]
    [TestCase("0")]
    public void AnUnknownMethod_IsRefused_AtMethod(string? method)
    {
        var body = Body();
        body["method"] = method;

        Errors(body).Select(error => error.Field).ShouldBe(["Method"]);
    }

    [Test]
    public void Documents_WithARepeat_ASixthEntry_OrNoneForInPerson_AreRefused_AtDocuments()
    {
        var id = Guid.NewGuid();
        var repeated = Body();
        repeated["documents"] = new JsonArray(id.ToString(), id.ToString());
        var six = Body();
        six["documents"] = new JsonArray(Enumerable.Range(0, 6).Select(_ => (JsonNode?)Guid.NewGuid().ToString()).ToArray());
        var none = Body();
        none["documents"] = new JsonArray();
        var certifiedNone = Body("CertifiedCopy");
        certifiedNone["documents"] = null;

        foreach (var body in new[] { repeated, six, none, certifiedNone })
        {
            Errors(body).Select(error => error.Field).ShouldBe(["Documents"]);
        }
    }

    [Test]
    public void ASourceForAnotherMethod_AndNoneForElectronic_AreRefused()
    {
        var sent = Body();
        sent["source"] = "Example Identity Service";
        sent["sourceReference"] = "CHK-0000123";
        var missing = Body("Electronic");

        Errors(sent).Select(error => error.Field).ShouldBe(["Source", "SourceReference"]);
        Errors(missing).Select(error => error.Field).ShouldBe(["Source"]);
    }

    [Test]
    public void Other_NeedsANote_AndANoteIsAtMost1000Characters()
    {
        var other = Body("Other");
        var longNote = Body();
        longNote["note"] = new string('n', 1001);

        Errors(other).ShouldBe([("Note", "Note is required for the method Other.")]);
        Errors(longNote).ShouldBe([("Note", "Note must be at most 1000 characters.")]);
    }

    [TestCase(null)]
    [TestCase("16/12/2026")]
    [TestCase("2026-12-18")]
    [TestCase("1899-12-31")]
    public void AVerifiedOnThatIsMissingNoDayOrOutOfRange_IsRefused_AtVerifiedOn(string? verifiedOn)
    {
        var body = Body();
        body["verifiedOn"] = verifiedOn;

        var errors = Errors(body);

        errors.Select(error => error.Field).ShouldBe(["VerifiedOn"]);
        if (verifiedOn is not null)
        {
            errors.ShouldAllBe(error => !error.Message.Contains(verifiedOn));
        }
    }

    [Test]
    public void TheDayAfterTodayInUtc_AndAnEarlierDay_AreVerifiedOnDays()
    {
        foreach (var day in new[] { "2026-12-17", "2026-11-30" })
        {
            var body = Body();
            body["verifiedOn"] = day;
            Validate(body).IsValid.ShouldBeTrue();
        }
    }

    [Test]
    public void ABodyWithoutRowVersion_IsRefused_AtRowVersion()
    {
        var body = Body();
        body.Remove("rowVersion");

        Errors(body).ShouldBe([("RowVersion", "RowVersion is required.")]);
    }

    [Test]
    public void ABodyWithAName_DoesNotRead()
    {
        var body = Body();
        body["familyName"] = "Lee";

        Should.Throw<JsonException>(() => body.Deserialize<RecordIdentityVerificationCommand>(JsonSerializerOptions.Web));
    }

    [Test]
    public void NoMessage_HoldsAValueSent()
    {
        var body = Body("Other");
        body["source"] = "Secret Service Name";
        body["note"] = new string('q', 1001);

        Errors(body).ShouldAllBe(error => !error.Message.Contains("Secret") && !error.Message.Contains("qqq"));
    }

    [Test]
    public void TheCommand_PrintsTheCustomerAndTheParty_AndNoValue()
    {
        var body = Body("Electronic");
        body["source"] = "Example Identity Service";
        body["note"] = "A private note";
        var command = body.Deserialize<RecordIdentityVerificationCommand>(JsonSerializerOptions.Web)!;
        command.CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        command.PartyId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        var text = command.ToString();

        text.ShouldContain("11111111-1111-1111-1111-111111111111");
        text.ShouldContain("22222222-2222-2222-2222-222222222222");
        text.ShouldNotContain("Example");
        text.ShouldNotContain("private");
        text.ShouldNotContain("2026-12-16");
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void AWithdrawalWithoutAReason_IsRefused_AtReason(string? reason)
    {
        var command = new JsonObject { ["reason"] = reason }
            .Deserialize<WithdrawIdentityVerificationCommand>(JsonSerializerOptions.Web)!;

        new WithdrawIdentityVerificationCommandValidator().Validate(command).Errors
            .Select(error => error.PropertyName).ShouldBe(["Reason"]);
    }

    [Test]
    public void AWithdrawal_PrintsNoReason()
    {
        var command = new JsonObject { ["reason"] = "Recorded for the wrong Customer." }
            .Deserialize<WithdrawIdentityVerificationCommand>(JsonSerializerOptions.Web)!;

        command.ToString().ShouldNotContain("wrong");
        new WithdrawIdentityVerificationCommandValidator().Validate(command).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnElectronicVerification_ThatRestsOnAnIdentityCheck_NeedsNoSource()
    {
        var body = Body("Electronic");
        body["identityChecks"] = new JsonArray(Guid.NewGuid().ToString());

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnElectronicVerification_WithNoCheckAndNoSource_IsRefusedAtSource()
    {
        var body = Body("Electronic");
        body["identityChecks"] = new JsonArray();

        Errors(body).ShouldBe([("Source", "An electronic verification names an identity check or a source.")]);
    }

    [Test]
    public void IdentityChecks_WithARepeat_OrASixthEntry_AreRefusedAtIdentityChecks()
    {
        var check = Guid.NewGuid().ToString();
        var repeated = Body();
        repeated["identityChecks"] = new JsonArray(check, check);
        var six = Body();
        six["identityChecks"] = new JsonArray(Enumerable.Range(0, 6).Select(_ => (JsonNode?)Guid.NewGuid().ToString()).ToArray());

        foreach (var body in new[] { repeated, six })
        {
            Errors(body).ShouldBe([("IdentityChecks",
                "IdentityChecks names a check that is not an answered check of this party's name and date of birth.")]);
        }
    }

    [Test]
    public void IdentityChecks_OnAVerificationOfTheAddressAlone_AreRefusedAtIdentityChecks()
    {
        var body = Body();
        body["verifies"] = new JsonArray("Address");
        body["identityChecks"] = new JsonArray(Guid.NewGuid().ToString());

        Errors(body).ShouldBe([("IdentityChecks", "An identity check supports a verification of the name or the date of birth.")]);
    }

    private static JsonObject ElectronicWithLink(string? mechanism, string? note = null, string? completedOn = null)
    {
        var body = Body("Electronic");
        body["source"] = "Example Identity Service";
        body["link"] = new JsonObject { ["mechanism"] = mechanism, ["note"] = note, ["completedOn"] = completedOn };
        return body;
    }

    [Test]
    public void AnElectronicVerification_WithAnOpenLinkByFirstPayment_IsValid_AndOneCompleteByAVisit_Too()
    {
        Validate(ElectronicWithLink("FirstPayment", "Told to pay from their own account.")).IsValid.ShouldBeTrue();
        Validate(ElectronicWithLink("InPersonVisit", null, "2026-12-16")).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ALink_OnAnotherMethod_IsRefusedAtLink()
    {
        var body = Body();
        body["link"] = new JsonObject { ["mechanism"] = "InPersonVisit", ["note"] = null, ["completedOn"] = null };

        Errors(body).ShouldBe([("Link", "Only an electronic verification takes a link.")]);
    }

    private static IEnumerable<TestCaseData> WrongLinks()
    {
        const string shape =
            "Link must give a mechanism of Biometric, FirstPayment, InPersonVisit or Other, a note of at most 1,000 characters, and completedOn as null or a date from 1900-01-01 to the day after the current UTC day.";
        yield return new TestCaseData(ElectronicWithLink("Selfie"), shape).SetName("AnUnknownMechanism_IsRefusedAtLink");
        yield return new TestCaseData(ElectronicWithLink(null), shape).SetName("NoMechanism_IsRefusedAtLink");
        yield return new TestCaseData(ElectronicWithLink("Biometric", null, "16/12/2026"), shape).SetName("ADayOfAnotherForm_IsRefusedAtLink");
        yield return new TestCaseData(ElectronicWithLink("Biometric", new string('n', 1001)), shape).SetName("ANoteOver1000_IsRefusedAtLink");
        yield return new TestCaseData(ElectronicWithLink("Other"), "A link by Other needs a note.").SetName("OtherWithoutANote_IsRefusedAtLink");
        yield return new TestCaseData(
                ElectronicWithLink("FirstPayment", null, "2026-12-16"),
                "A link by FirstPayment is completed once the payment has arrived, so completedOn must be null.")
            .SetName("FirstPaymentWithADay_IsRefusedAtLink");
    }

    [TestCaseSource(nameof(WrongLinks))]
    public void AWrongLink_IsRefusedAtLink(JsonObject body, string message)
    {
        Errors(body).ShouldBe([("Link", message)]);
    }

    [Test]
    public void ALinkWithAFieldNoRuleNames_IsRefused_ByTheReader()
    {
        var body = ElectronicWithLink("Biometric");
        body["link"]!["provider"] = "Sample";

        Should.Throw<JsonException>(() => body.Deserialize<RecordIdentityVerificationCommand>(JsonSerializerOptions.Web));
    }

    private static JsonObject Body(string method = "InPerson") => new()
    {
        ["verifies"] = new JsonArray("Name", "DateOfBirth"),
        ["method"] = method,
        ["documents"] = new JsonArray(Guid.NewGuid().ToString()),
        ["verifiedOn"] = "2026-12-16",
        ["rowVersion"] = "AAAAAAAAB9E="
    };

    private static (string Field, string Message)[] Errors(JsonObject body) =>
        Validate(body).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    private static ValidationResult Validate(JsonObject body)
    {
        var command = body.Deserialize<RecordIdentityVerificationCommand>(JsonSerializerOptions.Web)!;
        return new RecordIdentityVerificationCommandValidator(new FixedTime(Now)).Validate(command);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

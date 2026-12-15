using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-records R5, R9 to R11, R14 to R17, R22, R23; due-diligence-enhanced R6 to R10: the 400s of
/// §8.2, each at its field.</summary>
public class SaveCustomerDueDiligenceValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 2, 10, 0, TimeSpan.Zero);

    private const string PartiesMessage = "Parties must hold the customer once, and each party as a person or an entity.";

    private const string HolderKindMessage = "HolderKind must be Individual, Company or Trust.";

    [Test]
    public void TheWholeDocument_IsValid()
    {
        Validate(Body()).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ADocumentWithNothingFilledIn_IsValid()
    {
        var body = new JsonObject
        {
            ["holderKind"] = "Individual",
            ["parties"] = new JsonArray(new JsonObject { ["role"] = "Customer", ["person"] = new JsonObject() }),
            ["rowVersion"] = null
        };

        Validate(body).IsValid.ShouldBeTrue();
    }

    [TestCase(null)]
    [TestCase("individual")]
    [TestCase("Partnership")]
    [TestCase("Martian")]
    public void AHolderKindThatIsNotOneOfTheThree_IsRefused_AtHolderKind(string? holderKind)
    {
        var body = Body();
        body["holderKind"] = holderKind;

        Errors(body).ShouldBe([("HolderKind", HolderKindMessage)]);
    }

    [Test]
    public void AMissingHolderKind_IsRefused_AtHolderKind()
    {
        var body = Body();
        body.Remove("holderKind");

        Errors(body).ShouldBe([("HolderKind", HolderKindMessage)]);
    }

    [TestCase("Company")]
    [TestCase("Trust")]
    public void ACompanyOrATrust_WithAnEntity_IsValid(string holderKind)
    {
        Validate(EntityBody(holderKind)).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ATrust_WithItsClassesAndObjects_IsValid()
    {
        var body = EntityBody("Trust");
        Entity(body)["beneficiaryClasses"] = "The children and grandchildren.";
        Entity(body)["charitableObjects"] = "The relief of poverty.";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ACompanyOrATrust_WithAPerson_IsRefused_AtParties()
    {
        var body = Body();
        body["holderKind"] = "Company";

        Errors(body).ShouldBe([("Parties", PartiesMessage)]);
    }

    [Test]
    public void AnIndividual_WithAnEntity_IsRefused_AtParties()
    {
        var body = EntityBody("Trust");
        body["holderKind"] = "Individual";

        Errors(body).ShouldBe([("Parties", PartiesMessage)]);
    }

    [Test]
    public void AnEntryWithBothAPersonAndAnEntity_IsRefused_AtParties()
    {
        var body = EntityBody("Company");
        Party(body)["person"] = new JsonObject();

        Errors(body).ShouldBe([("Parties", PartiesMessage)]);
    }

    [TestCase("legalName", "LegalName", 200)]
    [TestCase("legalForm", "LegalForm", 200)]
    [TestCase("registrationNumber", "RegistrationNumber", 50)]
    [TestCase("structure", "Structure", 2000)]
    public void AnEntityTextOverItsLimit_IsRefused_AtItsField(string json, string field, int limit)
    {
        var body = EntityBody("Company");
        Entity(body)[json] = new string('e', limit);
        Validate(body).IsValid.ShouldBeTrue();

        Entity(body)[json] = new string('e', limit + 1);
        Errors(body).ShouldBe([(field, $"{field} must be at most {limit} characters.")]);
    }

    [TestCase("XX")]
    [TestCase("NZL")]
    public void AnEntityCountryThatIsNotACode_IsRefused_AtCountry(string country)
    {
        var body = EntityBody("Company");
        Entity(body)["country"] = country;

        Errors(body).ShouldBe([("Country", "Country must be an ISO 3166-1 alpha-2 country code.")]);
    }

    [TestCase("1599-12-31")]
    [TestCase("2026-12-16")]
    [TestCase("2015-02-30")]
    [TestCase("2/6/2015")]
    public void AFormedOnOutsideItsRange_OrNotADay_IsRefused_AtFormedOn(string formedOn)
    {
        var body = EntityBody("Company");
        Entity(body)["formedOn"] = formedOn;

        Errors(body).ShouldBe([("FormedOn", "FormedOn must be a date from 1600-01-01 to the day after the current UTC day.")]);
    }

    [Test]
    public void AFormedOnOfTheDayAfterToday_IsValid()
    {
        var body = EntityBody("Company");
        Entity(body)["formedOn"] = "2026-12-15";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnEntityAddressWithoutLines_IsRefused_AtLines()
    {
        var body = EntityBody("Company");
        Entity(body)["address"] = new JsonObject { ["lines"] = new JsonArray(), ["country"] = "NZ" };

        Errors(body).ShouldBe([("Lines", "Lines must hold 1 to 4 lines, each of 1 to 100 characters.")]);
    }

    [TestCase("beneficiaryClasses", "BeneficiaryClasses")]
    [TestCase("charitableObjects", "CharitableObjects")]
    public void ClassesOrObjects_OnACompany_AreRefused_AtTheirField(string json, string field)
    {
        var body = EntityBody("Company");
        Entity(body)[json] = "The staff.";

        Errors(body).ShouldBe([(field, $"{field} is taken on the customer party of a trust.")]);
    }

    [TestCase("beneficiaryClasses", "BeneficiaryClasses")]
    [TestCase("charitableObjects", "CharitableObjects")]
    public void ClassesOrObjectsOver2000_AreRefused_AtTheirField(string json, string field)
    {
        var body = EntityBody("Trust");
        Entity(body)[json] = new string('c', 2001);

        Errors(body).ShouldBe([(field, $"{field} must be at most 2000 characters.")]);
    }

    [Test]
    public void AnUnknownEntityField_IsRefused()
    {
        var body = EntityBody("Company");
        Entity(body)["taxNumber"] = "123";

        Should.Throw<JsonException>(() => Validate(body));
    }

    [Test]
    public void NoEntityMessage_RepeatsAValueThatWasSent()
    {
        var body = EntityBody("Company");
        Entity(body)["legalName"] = "Q" + new string('z', 200);
        Entity(body)["structure"] = "Q" + new string('z', 2000);
        Entity(body)["beneficiaryClasses"] = "Qzzzz";

        var messages = Validate(body).Errors.Select(error => error.ErrorMessage).ToList();

        messages.Count.ShouldBe(3);
        messages.ShouldAllBe(message => !message.Contains("zz"));
    }

    [Test]
    public void PartiesMissingOrEmpty_AreRefused_AtParties()
    {
        var missing = Body();
        missing.Remove("parties");
        var empty = Body();
        empty["parties"] = new JsonArray();
        var nullParties = Body();
        nullParties["parties"] = null;

        foreach (var body in new[] { missing, empty, nullParties })
        {
            Errors(body).ShouldBe([("Parties", PartiesMessage)]);
        }
    }

    [Test]
    public void TwoParties_AreRefused_AtParties()
    {
        var body = Body();
        Parties(body).Add(Party(body).DeepClone());

        Errors(body).ShouldBe([("Parties", PartiesMessage)]);
    }

    [TestCase("Owner")]
    [TestCase(null)]
    public void ARoleThatIsNotCustomer_IsRefused_AtParties(string? role)
    {
        var body = Body();
        Party(body)["role"] = role;

        Errors(body).ShouldBe([("Parties", PartiesMessage)]);
    }

    [Test]
    public void APartyWithoutPerson_OrANullParty_IsRefused_AtParties()
    {
        var withoutPerson = Body();
        Party(withoutPerson).Remove("person");
        var nullParty = Body();
        nullParty["parties"] = new JsonArray((JsonNode?)null);

        Errors(withoutPerson).ShouldBe([("Parties", PartiesMessage)]);
        Errors(nullParty).ShouldBe([("Parties", PartiesMessage)]);
    }

    [Test]
    public void ATrust_WithARelatedPersonAndARelatedEntity_IsValid()
    {
        var body = EntityBody("Trust");
        Parties(body).Add(Robin());
        Parties(body).Add(TrusteeCompany());

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnIndividual_WithAPartyThatActsOnBehalf_IsValid()
    {
        var body = Body();
        Parties(body).Add(new JsonObject
        {
            ["role"] = "Related",
            ["person"] = new JsonObject { ["firstName"] = "Sam", ["familyName"] = "Lee" },
            ["actsOnBehalf"] = true,
            ["authority"] = "Enduring power of attorney of 3 March 2028, in effect."
        });

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void ARelatedEntryWithoutAnObject_OrWithBoth_IsRefused_AtParties()
    {
        var neither = EntityBody("Trust");
        var related = Robin();
        related.Remove("person");
        Parties(neither).Add(related);
        var both = EntityBody("Trust");
        var twice = Robin();
        twice["entity"] = new JsonObject { ["legalName"] = "Robin Limited" };
        Parties(both).Add(twice);

        Errors(neither).ShouldBe([("Parties", PartiesMessage)]);
        Errors(both).ShouldBe([("Parties", PartiesMessage)]);
    }

    [TestCase("positions")]
    [TestCase("beneficialOwner")]
    [TestCase("actsOnBehalf")]
    [TestCase("authority")]
    [TestCase("holdsLogin")]
    [TestCase("note")]
    public void AFieldOfARelatedParty_OnTheCustomerEntry_IsRefused_AtParties(string field)
    {
        var body = EntityBody("Trust");
        Party(body)[field] = Robin()[field]!.DeepClone();
        Parties(body).Add(Robin());

        Errors(body).ShouldBe([("Parties", PartiesMessage)]);
    }

    [Test]
    public void ThirtyEntries_AreValid_AndAThirtyFirstIsRefused_AtParties()
    {
        var body = EntityBody("Trust");
        for (var index = 0; index < 29; index++)
        {
            var related = Robin();
            related["holdsLogin"] = false;
            Parties(body).Add(related);
        }

        Validate(body).IsValid.ShouldBeTrue();
        Parties(body).Add(Robin());
        Errors(body).ShouldBe([("Parties", "A record holds at most 30 parties.")]);
    }

    [Test]
    public void AnIdTwice_IsRefused_AtParties()
    {
        var body = EntityBody("Trust");
        var id = Guid.NewGuid().ToString();
        var first = Robin();
        first["id"] = id;
        var second = TrusteeCompany();
        second["id"] = id;
        Parties(body).Add(first);
        Parties(body).Add(second);

        Errors(body).ShouldBe([("Parties", PartiesMessage)]);
    }

    [TestCase("Director")]
    [TestCase("Partner")]
    public void APositionOfAnotherKind_OrAnUnknownOne_IsRefused_AtPositions(string position)
    {
        var body = EntityBody("Trust");
        var related = Robin();
        related["positions"] = new JsonArray("Trustee", position);
        Parties(body).Add(related);

        Errors(body).ShouldBe([("Positions", "Positions must name positions of this kind of holder, without a repeat.")]);
    }

    [Test]
    public void ARepeatedPosition_IsRefused_AtPositions()
    {
        var body = EntityBody("Trust");
        var related = Robin();
        related["positions"] = new JsonArray("Trustee", "Trustee");
        Parties(body).Add(related);

        Errors(body).ShouldBe([("Positions", "Positions must name positions of this kind of holder, without a repeat.")]);
    }

    [Test]
    public void ABeneficialOwnerThatIsAnEntity_IsRefused_AtBeneficialOwner()
    {
        var body = EntityBody("Trust");
        var related = TrusteeCompany();
        related["beneficialOwner"] = new JsonArray("Control");
        Parties(body).Add(related);

        Errors(body).ShouldBe([("BeneficialOwner", "A beneficial owner is a person.")]);
    }

    [TestCase("Influence")]
    [TestCase("Control,Control")]
    [TestCase("")]
    public void AWrongBeneficialOwnership_IsRefused_AtBeneficialOwner(string bases)
    {
        var body = EntityBody("Trust");
        var related = Robin();
        related["beneficialOwner"] = new JsonArray(
            bases.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(basis => (JsonNode?)basis).ToArray());
        Parties(body).Add(related);

        Errors(body).ShouldBe([("BeneficialOwner", "BeneficialOwner must name Ownership, Control or both, without a repeat.")]);
    }

    [Test]
    public void AnAuthorityWithoutActing_IsRefused_AtAuthority()
    {
        var body = EntityBody("Trust");
        var related = TrusteeCompany();
        related["authority"] = "Resolution of the directors.";
        Parties(body).Add(related);

        Errors(body).ShouldBe([("Authority", "Authority is given for a party that acts on behalf.")]);
    }

    [Test]
    public void AnAuthorityOver500_IsRefused_AtAuthority()
    {
        var body = EntityBody("Trust");
        var related = Robin();
        related["authority"] = new string('a', 501);
        Parties(body).Add(related);

        Errors(body).ShouldBe([("Authority", "Authority must be at most 500 characters.")]);
    }

    [Test]
    public void TheLogin_HeldByAnEntity_ByAPartyThatDoesNotAct_OrByTwo_IsRefused_AtHoldsLogin()
    {
        var entity = EntityBody("Trust");
        var company = TrusteeCompany();
        company["actsOnBehalf"] = true;
        company["holdsLogin"] = true;
        Parties(entity).Add(company);
        var notActing = EntityBody("Trust");
        var robin = Robin();
        robin["actsOnBehalf"] = false;
        robin["authority"] = null;
        Parties(notActing).Add(robin);
        var two = EntityBody("Trust");
        Parties(two).Add(Robin());
        Parties(two).Add(Robin());

        foreach (var body in new[] { entity, notActing, two })
        {
            Errors(body).ShouldBe([("HoldsLogin", "HoldsLogin names one person who acts on behalf.")]);
        }
    }

    [Test]
    public void ANoteOver1000_IsRefused_AtNote()
    {
        var body = EntityBody("Trust");
        var related = TrusteeCompany();
        related["note"] = new string('n', 1001);
        Parties(body).Add(related);

        Errors(body).ShouldBe([("Note", "Note must be at most 1000 characters.")]);
    }

    [Test]
    public void ARelatedPartyThatIsNothingToTheCustomer_IsRefused_AtParties()
    {
        var body = EntityBody("Trust");
        Parties(body).Add(new JsonObject
        {
            ["role"] = "Related",
            ["person"] = new JsonObject { ["familyName"] = "Harper" },
            ["note"] = "A friend of the family."
        });

        Errors(body).ShouldBe([("Parties", "A related party needs a position, a beneficial ownership or an authority to act.")]);
    }

    [Test]
    public void ARelatedPersonsParticulars_AreCheckedAsTheCustomers()
    {
        var body = EntityBody("Trust");
        var related = Robin();
        ((JsonObject)related["person"]!)["dateOfBirth"] = "1971-02-30";
        Parties(body).Add(related);

        Errors(body).Select(error => error.Field).ShouldBe(["DateOfBirth"]);
    }

    [Test]
    public void ClassesOnARelatedEntity_AreRefused_AtBeneficiaryClasses()
    {
        var body = EntityBody("Trust");
        var related = TrusteeCompany();
        ((JsonObject)related["entity"]!)["beneficiaryClasses"] = "Its staff.";
        Parties(body).Add(related);

        Errors(body).ShouldBe([("BeneficiaryClasses", "BeneficiaryClasses is taken on the customer party of a trust.")]);
    }

    [TestCase("firstName", "FirstName")]
    [TestCase("middleNames", "MiddleNames")]
    [TestCase("familyName", "FamilyName")]
    public void ANameOf101Characters_IsRefused_AtItsField(string json, string field)
    {
        var body = Body();
        Person(body)[json] = new string('n', 101);

        Errors(body).ShouldBe([(field, $"{field} must be at most 100 characters.")]);
    }

    [Test]
    public void MiddleNamesWithoutAFirstName_AreRefused_AtMiddleNames()
    {
        var body = Body();
        Person(body)["firstName"] = " ";

        Errors(body).ShouldBe([("MiddleNames", "MiddleNames needs FirstName.")]);
    }

    [TestCase("1984-02-30")]
    [TestCase("17/03/1984")]
    [TestCase("1984-3-17")]
    [TestCase("1899-12-31")]
    [TestCase("2026-12-15")]
    [TestCase("")]
    public void ADateOfBirthThatIsNoDay_Before1900_OrAfterToday_IsRefused_AtDateOfBirth(string dateOfBirth)
    {
        var body = Body();
        Person(body)["dateOfBirth"] = dateOfBirth;

        Errors(body).ShouldBe([("DateOfBirth", "DateOfBirth must be a date from 1900-01-01 to today.")]);
    }

    [TestCase("1900-01-01")]
    [TestCase("2026-12-14")]
    public void ADateOfBirthOnTheBounds_IsValid(string dateOfBirth)
    {
        var body = Body();
        Person(body)["dateOfBirth"] = dateOfBirth;

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnAddressWithNoLineAnEmptyLineAFifthLineOrALongLine_IsRefused_AtLines()
    {
        var cases = new JsonNode?[]
        {
            null,
            new JsonArray(),
            new JsonArray("12 Example Street", ""),
            new JsonArray("1", "2", "3", "4", "5"),
            new JsonArray(new string('l', 101))
        };
        foreach (var lines in cases)
        {
            var body = Body();
            Address(body)["lines"] = lines?.DeepClone();

            Errors(body).ShouldBe([("Lines", "Lines must hold 1 to 4 lines, each of 1 to 100 characters.")]);
        }
    }

    [TestCase(null)]
    [TestCase("XX")]
    [TestCase("New Zealand")]
    public void AnAddressWithNoCountryOrACodeNotInCountries_IsRefused_AtCountry(string? country)
    {
        var body = Body();
        Address(body)["country"] = country;

        Errors(body).ShouldBe([("Country", "Country must be an ISO 3166-1 alpha-2 country code.")]);
    }

    [Test]
    public void ALowerCaseCountry_IsValid()
    {
        var body = Body();
        Address(body)["country"] = "nz";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [TestCase("purpose", "Purpose")]
    [TestCase("sourceOfFunds", "SourceOfFunds")]
    [TestCase("expectedActivity", "ExpectedActivity")]
    public void ATextOf1000Characters_IsValid_AndOf1001_IsRefused_AtItsField(string json, string field)
    {
        var body = Body();
        Relationship(body)[json] = new string('t', 1000);
        Validate(body).IsValid.ShouldBeTrue();

        Relationship(body)[json] = new string('t', 1001);

        Errors(body).ShouldBe([(field, $"{field} must be at most 1000 characters.")]);
    }

    [TestCase("60000.12345")]
    [TestCase("-1")]
    [TestCase("1000000000000")]
    public void AnAmountWithFiveDecimalPlaces_Negative_OrTooLarge_IsRefused_AtAmount(string amount)
    {
        var body = Body();
        Deposits(body)["amount"] = JsonNode.Parse(amount);

        Errors(body).ShouldBe([("Amount", "Amount must be 0 or more, below 1,000,000,000,000, with at most 4 decimal places.")]);
    }

    [Test]
    public void ExpectedDepositsWithoutAnAmount_AreRefused_AtAmount()
    {
        var body = Body();
        Deposits(body).Remove("amount");

        Errors(body).ShouldBe([("Amount", "Amount is required.")]);
    }

    [TestCase(null)]
    [TestCase("XYZ")]
    [TestCase("JPY")]
    public void ExpectedDepositsWithoutAnEnabledCurrency_AreRefused_AtCurrency(string? currency)
    {
        var body = Body();
        Deposits(body)["currency"] = currency;

        Errors(body).ShouldBe([("Currency", "Currency must be an enabled currency of the catalog.")]);
    }

    [Test]
    public void ALowerCaseEnabledCurrency_IsValid()
    {
        var body = Body();
        Deposits(body)["currency"] = "nzd";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void NoRowVersionInTheBody_IsRefused_AtRowVersion()
    {
        var body = Body();
        body.Remove("rowVersion");

        Errors(body).ShouldBe([("RowVersion", "RowVersion is required; send null while the customer has no record.")]);
    }

    [Test]
    public void NoMessage_RepeatsAValueThatWasSent()
    {
        var body = Body();
        Person(body)["familyName"] = "Q" + new string('z', 100);
        Person(body)["dateOfBirth"] = "2099-01-01";
        Address(body)["lines"] = new JsonArray("Zyx " + new string('z', 100));
        Address(body)["country"] = "QQ";
        Relationship(body)["purpose"] = "Q" + new string('z', 1000);
        Deposits(body)["currency"] = "QQQ";

        var messages = Validate(body).Errors.Select(error => error.ErrorMessage).ToList();

        messages.Count.ShouldBe(6);
        messages.ShouldAllBe(message => !message.Contains("zz") && !message.Contains("QQ") && !message.Contains("2099"));
    }

    private const string CircumstancesMessage =
        "Circumstances must name one or more of HighRiskCountry, PoliticallyExposedPerson, UnusualTransactions, AssessedRisk, PersonalAssetVehicle and NomineeArrangement, without a repeat.";

    private const string ExaminesMessage = "Examines must name SourceOfWealth, SourceOfFunds or both.";

    private const string ReasonMessage = "Reason is required and must be at most 1000 characters.";

    private static JsonObject Enhanced() => new()
    {
        ["circumstances"] = new JsonArray("AssessedRisk"),
        ["reason"] = "Non-resident, and a first deposit of about NZD 1.5 million.",
        ["examines"] = new JsonArray("SourceOfWealth", "SourceOfFunds")
    };

    [Test]
    public void TheEnhancedPart_AndTheSourceOfWealth_AreValid()
    {
        var body = Body();
        body["enhanced"] = Enhanced();
        Relationship(body)["sourceOfWealth"] = "Founded and sold a business.";

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AnEnhancedPartThatIsNull_IsValid()
    {
        var body = Body();
        body["enhanced"] = null;

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void AllFourCircumstances_AreValid()
    {
        var body = Body();
        var enhanced = Enhanced();
        enhanced["circumstances"] = new JsonArray("HighRiskCountry", "PoliticallyExposedPerson", "UnusualTransactions", "AssessedRisk");
        body["enhanced"] = enhanced;

        Validate(body).IsValid.ShouldBeTrue();
    }

    [TestCase("Individual", "PersonalAssetVehicle")]
    [TestCase("Individual", "NomineeArrangement")]
    [TestCase("Trust", "NomineeArrangement")]
    public void ACircumstanceTheKindCannotHave_IsRefused_AtCircumstances(string holderKind, string circumstance)
    {
        var body = holderKind == "Individual" ? Body() : EntityBody(holderKind);
        var enhanced = Enhanced();
        enhanced["circumstances"] = new JsonArray(circumstance);
        body["enhanced"] = enhanced;

        Errors(body).ShouldBe([("Circumstances", "Circumstances names a circumstance this kind of holder cannot have.")]);
    }

    [TestCase("Trust", "PersonalAssetVehicle")]
    [TestCase("Company", "PersonalAssetVehicle")]
    [TestCase("Company", "NomineeArrangement")]
    public void ACircumstanceTheKindMayHave_IsValid(string holderKind, string circumstance)
    {
        var body = EntityBody(holderKind);
        var enhanced = Enhanced();
        enhanced["circumstances"] = new JsonArray(circumstance);
        body["enhanced"] = enhanced;

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void RiskMitigated_ForATrustWhoseOnlyCircumstanceIsPersonalAssetVehicle_IsValid()
    {
        var body = EntityBody("Trust");
        body["enhanced"] = Mitigated("PersonalAssetVehicle");

        Validate(body).IsValid.ShouldBeTrue();
    }

    [Test]
    public void RiskMitigated_ForACompany_OrWithAnotherCircumstance_IsRefused_AtRiskMitigated()
    {
        const string Message = "RiskMitigated is taken for a trust whose only circumstance is PersonalAssetVehicle.";
        var company = EntityBody("Company");
        company["enhanced"] = Mitigated("PersonalAssetVehicle");
        var second = EntityBody("Trust");
        second["enhanced"] = Mitigated("PersonalAssetVehicle", "AssessedRisk");
        var individual = Body();
        individual["enhanced"] = Mitigated("AssessedRisk");

        foreach (var body in new[] { company, second, individual })
        {
            Errors(body).ShouldBe([("RiskMitigated", Message)]);
        }
    }

    [Test]
    public void RiskMitigatedOver1000_IsRefused_AtRiskMitigated()
    {
        var body = EntityBody("Trust");
        var enhanced = Mitigated("PersonalAssetVehicle");
        enhanced["riskMitigated"] = new string('m', 1001);
        body["enhanced"] = enhanced;

        Errors(body).ShouldBe([("RiskMitigated", "RiskMitigated must be at most 1000 characters.")]);
    }

    private static JsonObject Mitigated(params string[] circumstances)
    {
        var enhanced = Enhanced();
        enhanced["circumstances"] = new JsonArray(circumstances.Select(name => (JsonNode?)name).ToArray());
        enhanced["riskMitigated"] = "A family trust of two New Zealand residents.";
        return enhanced;
    }

    private static IEnumerable<TestCaseData> WrongCircumstances()
    {
        yield return new TestCaseData((JsonNode?)null).SetName("NoCircumstancesField");
        yield return new TestCaseData((JsonNode)new JsonArray()).SetName("NoCircumstance");
        yield return new TestCaseData((JsonNode)new JsonArray("AssessedRisk", "AssessedRisk")).SetName("ARepeat");
        yield return new TestCaseData((JsonNode)new JsonArray("Trust")).SetName("TheNameTrustThatPersonalAssetVehicleReplaced");
        yield return new TestCaseData((JsonNode)new JsonArray("assessedRisk")).SetName("AnotherCase");
        yield return new TestCaseData((JsonNode)new JsonArray("Suspicion")).SetName("AnUnknownName");
        yield return new TestCaseData((JsonNode)new JsonArray((JsonNode?)null)).SetName("ANullName");
    }

    [TestCaseSource(nameof(WrongCircumstances))]
    public void WrongCircumstances_AreRefused_AtCircumstances(JsonNode? circumstances)
    {
        var body = Body();
        var enhanced = Enhanced();
        enhanced["circumstances"] = circumstances;
        body["enhanced"] = enhanced;

        Errors(body).ShouldBe([("Circumstances", CircumstancesMessage)]);
    }

    private static IEnumerable<TestCaseData> WrongSources()
    {
        yield return new TestCaseData((JsonNode?)null).SetName("NoExaminesField");
        yield return new TestCaseData((JsonNode)new JsonArray()).SetName("NoSource");
        yield return new TestCaseData((JsonNode)new JsonArray("SourceOfFunds", "SourceOfFunds")).SetName("ARepeat");
        yield return new TestCaseData((JsonNode)new JsonArray("SourceOfIncome")).SetName("AnUnknownName");
    }

    [TestCaseSource(nameof(WrongSources))]
    public void WrongSources_AreRefused_AtExamines(JsonNode? examines)
    {
        var body = Body();
        var enhanced = Enhanced();
        enhanced["examines"] = examines;
        body["enhanced"] = enhanced;

        Errors(body).ShouldBe([("Examines", ExaminesMessage)]);
    }

    [TestCase(null)]
    [TestCase("  ")]
    public void NoReason_IsRefused_AtReason(string? reason)
    {
        var body = Body();
        var enhanced = Enhanced();
        enhanced["reason"] = reason;
        body["enhanced"] = enhanced;

        Errors(body).ShouldBe([("Reason", ReasonMessage)]);
    }

    [Test]
    public void AReasonOf1001_IsRefused_AtReason_AndOneOf1000IsValid()
    {
        var body = Body();
        var enhanced = Enhanced();
        enhanced["reason"] = new string('r', 1000);
        body["enhanced"] = enhanced;
        Validate(body).IsValid.ShouldBeTrue();

        enhanced["reason"] = new string('r', 1001);
        Errors(body).ShouldBe([("Reason", ReasonMessage)]);
    }

    [Test]
    public void AnEmptyEnhancedPart_IsRefused_AtEachOfItsThreeFields()
    {
        var body = Body();
        body["enhanced"] = new JsonObject();

        Errors(body).Select(error => error.Field).ShouldBe(["Circumstances", "Reason", "Examines"]);
    }

    [Test]
    public void ASourceOfWealthOf1001_IsRefused_AtSourceOfWealth()
    {
        var body = Body();
        Relationship(body)["sourceOfWealth"] = new string('w', 1001);

        Errors(body).ShouldBe([("SourceOfWealth", "SourceOfWealth must be at most 1000 characters.")]);
    }

    [Test]
    public void NoMessage_RepeatsAReasonOrASourceOfWealthThatWasSent()
    {
        var body = Body();
        var enhanced = Enhanced();
        enhanced["reason"] = "Q" + new string('z', 1000);
        body["enhanced"] = enhanced;
        Relationship(body)["sourceOfWealth"] = "Q" + new string('z', 1000);

        var messages = Validate(body).Errors.Select(error => error.ErrorMessage).ToList();

        messages.Count.ShouldBe(2);
        messages.ShouldAllBe(message => !message.Contains("zz"));
    }

    private static JsonObject Body() => new()
    {
        ["holderKind"] = "Individual",
        ["parties"] = new JsonArray(new JsonObject
        {
            ["role"] = "Customer",
            ["person"] = new JsonObject
            {
                ["firstName"] = "Jordan",
                ["middleNames"] = "Mere",
                ["familyName"] = "Lee",
                ["dateOfBirth"] = "1984-03-17",
                ["address"] = new JsonObject
                {
                    ["lines"] = new JsonArray("12 Example Street", "Kelburn", "Wellington 6012"),
                    ["country"] = "NZ"
                }
            }
        }),
        ["relationship"] = new JsonObject
        {
            ["purpose"] = "Long-term savings.",
            ["sourceOfFunds"] = "Salary.",
            ["expectedDeposits"] = new JsonObject { ["amount"] = 60000, ["currency"] = "NZD" },
            ["expectedActivity"] = "Monthly."
        },
        ["rowVersion"] = null
    };

    /// <summary>A company or a trust, its Customer party an entity with every field of R13 filled in.</summary>
    private static JsonObject EntityBody(string holderKind)
    {
        var body = Body();
        body["holderKind"] = holderKind;
        body["parties"] = new JsonArray(new JsonObject
        {
            ["role"] = "Customer",
            ["entity"] = new JsonObject
            {
                ["legalName"] = "Example Joinery Limited",
                ["legalForm"] = "New Zealand limited company",
                ["country"] = "NZ",
                ["registrationNumber"] = "1234567",
                ["formedOn"] = "2004-05-01",
                ["address"] = new JsonObject
                {
                    ["lines"] = new JsonArray("4 Example Lane", "Petone", "Lower Hutt 5012"),
                    ["country"] = "NZ"
                },
                ["structure"] = "One director, who owns 60 % of the shares."
            }
        });
        return body;
    }

    private static JsonObject Entity(JsonObject body) => Party(body)["entity"]!.AsObject();

    /// <summary>Robin Harper of due-diligence-entities §1.1: trustee and settlor, a beneficial owner by control, who acts
    /// for the trust and holds the login.</summary>
    private static JsonObject Robin() => new()
    {
        ["role"] = "Related",
        ["person"] = new JsonObject
        {
            ["firstName"] = "Robin",
            ["familyName"] = "Harper",
            ["dateOfBirth"] = "1971-09-04"
        },
        ["positions"] = new JsonArray("Trustee", "Settlor"),
        ["beneficialOwner"] = new JsonArray("Control"),
        ["actsOnBehalf"] = true,
        ["authority"] = "Trustee under the deed.",
        ["holdsLogin"] = true,
        ["note"] = "Gives instructions with one other trustee."
    };

    /// <summary>The trustee company of §1.1: a trustee that is not under due diligence.</summary>
    private static JsonObject TrusteeCompany() => new()
    {
        ["role"] = "Related",
        ["entity"] = new JsonObject { ["legalName"] = "Example Trustees (2015) Limited" },
        ["positions"] = new JsonArray("Trustee"),
        ["beneficialOwner"] = null,
        ["actsOnBehalf"] = false,
        ["authority"] = null,
        ["holdsLogin"] = false,
        ["note"] = "Independent trustee."
    };

    private static JsonArray Parties(JsonObject body) => body["parties"]!.AsArray();

    private static JsonObject Party(JsonObject body) => Parties(body)[0]!.AsObject();

    private static JsonObject Person(JsonObject body) => Party(body)["person"]!.AsObject();

    private static JsonObject Address(JsonObject body) => Person(body)["address"]!.AsObject();

    private static JsonObject Relationship(JsonObject body) => body["relationship"]!.AsObject();

    private static JsonObject Deposits(JsonObject body) => Relationship(body)["expectedDeposits"]!.AsObject();

    private static (string Field, string Message)[] Errors(JsonObject body) =>
        Validate(body).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    private static ValidationResult Validate(JsonObject body)
    {
        var command = body.Deserialize<SaveCustomerDueDiligenceCommand>(JsonSerializerOptions.Web)!;
        return new SaveCustomerDueDiligenceCommandValidator(new Catalog(), new FixedTime(Now)).Validate(command);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>NZD and USD are enabled; JPY is in the catalog and disabled.</summary>
    private sealed class Catalog : ICurrencyCatalog
    {
        private static readonly Currency[] Currencies =
        [
            Currency.Create("NZD", "New Zealand Dollar", 2),
            Currency.Create("USD", "US Dollar", 2),
            Currency.Create("JPY", "Japanese Yen", 0, isActive: false)
        ];

        public Currency? TryGet(string code) => Currencies.FirstOrDefault(currency => currency.Code == code);

        public IReadOnlyList<Currency> List(bool enabledOnly = false) =>
            Currencies.Where(currency => !enabledOnly || currency.IsActive).ToList();

        public bool IsActive(string code) => TryGet(code)?.IsActive == true;

        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

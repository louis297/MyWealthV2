using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.FactFinds;

/// <summary>Fact-finds R7, R9, R11, R12, R14 to R17, R25, R26: the 400s of §8.2, each at its key with its message.</summary>
public class SaveCustomerFactFindValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 2, 9, 0, TimeSpan.Zero);

    [Test]
    public void TheWholeDocument_IsValid()
    {
        Errors(Body()).ShouldBeEmpty();
    }

    [Test]
    public void FourPartsThatAreNull_OrLeftOut_AreValid()
    {
        Errors(new JsonObject
        {
            ["situation"] = null, ["needs"] = null, ["experience"] = null, ["goals"] = null, ["rowVersion"] = null
        }).ShouldBeEmpty();
        Errors(new JsonObject { ["rowVersion"] = null }).ShouldBeEmpty();
    }

    [Test]
    public void ABodyWithNoRowVersion_IsRefused()
    {
        Errors([]).ShouldBe([("RowVersion", "RowVersion is required; send null while the customer has no fact find.")]);
    }

    [TestCase("2026-12-28")]
    [TestCase("2026-12-29")]
    [TestCase("1900-01-01")]
    public void AStatedDay_UpToTheDayAfterTheCurrentUtcDay_IsTaken(string day)
    {
        foreach (var part in new[] { "situation", "needs", "experience", "goals" })
        {
            Errors(With(body => body[part]!["statedOn"] = day)).ShouldBeEmpty();
        }
    }

    [TestCase(null)]
    [TestCase("2026-12-30")]
    [TestCase("1899-12-31")]
    [TestCase("2026-02-30")]
    [TestCase("28/12/2026")]
    public void AnyOtherStatedDay_IsRefused_AtItsPart(string? day)
    {
        foreach (var part in new[] { "Situation", "Needs", "Experience", "Goals" })
        {
            Errors(With(body => body[part.ToLowerInvariant()]!["statedOn"] = day)).ShouldBe(
                [(part, $"{part}.StatedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.")]);
        }
    }

    [Test]
    public void ASituationWithOnlyADay_IsRefused()
    {
        Errors(With(body => body["situation"] = new JsonObject { ["statedOn"] = "2026-12-23", ["lines"] = new JsonArray() }))
            .ShouldBe([("Situation", "Situation must hold a line, SavingsPerYear or a Note.")]);
    }

    [TestCase("kind", null, "Kind of a line is required and must be Income, Spending, Asset or Debt.")]
    [TestCase("kind", "income", "Kind of a line is required and must be Income, Spending, Asset or Debt.")]
    [TestCase("kind", "0", "Kind of a line is required and must be Income, Spending, Asset or Debt.")]
    [TestCase("name", " ", "Name of a line is required and must be at most 100 characters.")]
    [TestCase("currency", null, "Currency of a line is required and must be an enabled currency of the catalog.")]
    [TestCase("currency", "JPY", "Currency of a line is required and must be an enabled currency of the catalog.")]
    [TestCase("currency", "XXX", "Currency of a line is required and must be an enabled currency of the catalog.")]
    public void ALineOutsideItsRules_IsRefused_AtLines(string field, string? value, string message)
    {
        Errors(With(body => body["situation"]!["lines"]![0]![field] = value)).ShouldBe([("Lines", message)]);
    }

    [TestCase(null)]
    [TestCase("0")]
    [TestCase("-1")]
    [TestCase("1.00001")]
    [TestCase("1000000000000")]
    public void AnAmountOfALineOutsideItsRule_IsRefused_AtLines(string? amount)
    {
        Errors(With(body => body["situation"]!["lines"]![0]!["amount"] = Number(amount))).ShouldBe(
            [("Lines", "Amount of a line is required and must be more than 0 and below 1,000,000,000,000, with at most 4 decimal places.")]);
    }

    [Test]
    public void A51stLine_IsRefused_AndALineThatIsNull_LacksEverything()
    {
        Errors(With(body => body["situation"]!["lines"] = Repeat(50, Line))).ShouldBeEmpty();
        Errors(With(body => body["situation"]!["lines"] = Repeat(51, Line)))
            .ShouldBe([("Lines", "Lines must hold at most 50 entries.")]);
        Errors(With(body => body["situation"]!["lines"] = new JsonArray((JsonNode?)null))).Select(error => error.Key)
            .ShouldBe(["Lines", "Lines", "Lines", "Lines"]);
    }

    [Test]
    public void TheSavingsPerYear_FollowTheirRules()
    {
        const string amount =
            "Amount of SavingsPerYear is required and must be 0 or more and below 1,000,000,000,000, with at most 4 decimal places.";
        const string currency = "Currency of SavingsPerYear is required and must be an enabled currency of the catalog.";

        Errors(Savings("0", "nzd")).ShouldBeEmpty();
        Errors(Savings("-1", "NZD")).ShouldBe([("SavingsPerYear", amount)]);
        Errors(Savings("1.00001", "NZD")).ShouldBe([("SavingsPerYear", amount)]);
        Errors(Savings(null, "NZD")).ShouldBe([("SavingsPerYear", amount)]);
        Errors(Savings("1", null)).ShouldBe([("SavingsPerYear", currency)]);
        Errors(Savings("1", "JPY")).ShouldBe([("SavingsPerYear", currency)]);

        static JsonObject Savings(string? amount, string? currency) => With(body =>
            body["situation"]!["savingsPerYear"] = new JsonObject { ["amount"] = Number(amount), ["currency"] = currency });
    }

    [Test]
    public void TheTexts_HoldAtMost2000Characters()
    {
        var longest = new string('x', 2000);
        Errors(With(body =>
        {
            body["situation"]!["note"] = longest;
            body["needs"]!["text"] = longest;
            body["experience"]!["text"] = longest;
        })).ShouldBeEmpty();
        Errors(With(body => body["situation"]!["note"] = longest + "x"))
            .ShouldBe([("Note", "Note must be at most 2000 characters.")]);
        foreach (var part in new[] { "Needs", "Experience" })
        {
            foreach (var text in new[] { null, " ", longest + "x" })
            {
                Errors(With(body => body[part.ToLowerInvariant()]!["text"] = text))
                    .ShouldBe([(part, $"{part}.Text is required and must be at most 2000 characters.")]);
            }
        }
    }

    [TestCase("name", null, "Name of a goal is required and must be at most 100 characters.")]
    [TestCase("importance", null, "Importance of a goal is required and must be Essential, Important or NiceToHave.")]
    [TestCase("importance", "Vital", "Importance of a goal is required and must be Essential, Important or NiceToHave.")]
    [TestCase("targetDate", "1899-12-31", "TargetDate of a goal must be a date from 1900-01-01 to 2200-12-31.")]
    [TestCase("targetDate", "2201-01-01", "TargetDate of a goal must be a date from 1900-01-01 to 2200-12-31.")]
    [TestCase("targetDate", "2051-06-31", "TargetDate of a goal must be a date from 1900-01-01 to 2200-12-31.")]
    [TestCase("targetDate", "", "TargetDate of a goal must be a date from 1900-01-01 to 2200-12-31.")]
    public void AGoalOutsideItsRules_IsRefused_AtGoals(string field, string? value, string message)
    {
        Errors(With(body => body["goals"]!["items"]![0]![field] = value)).ShouldBe([("Goals", message)]);
    }

    [Test]
    public void ATargetDateInThePast_IsTaken_AndSoIsNone()
    {
        Errors(With(body => body["goals"]!["items"]![0]!["targetDate"] = "2020-01-01")).ShouldBeEmpty();
        Errors(With(body => body["goals"]!["items"]![0]!["targetDate"] = null)).ShouldBeEmpty();
    }

    [Test]
    public void TheAmountOfAGoal_FollowsItsRules()
    {
        const string amount = "Amount of a goal must be more than 0 and below 1,000,000,000,000, with at most 4 decimal places.";
        const string currency = "Currency of a goal's amount is required and must be an enabled currency of the catalog.";

        Errors(Amount("0.0001", "usd")).ShouldBeEmpty();
        foreach (var refused in new[] { null, "0", "-1", "1.00001", "1000000000000" })
        {
            Errors(Amount(refused, "NZD")).ShouldBe([("Goals", amount)]);
        }

        Errors(Amount("1", null)).ShouldBe([("Goals", currency)]);
        Errors(Amount("1", "JPY")).ShouldBe([("Goals", currency)]);

        static JsonObject Amount(string? amount, string? currency) => With(body =>
            body["goals"]!["items"]![0]!["amount"] = new JsonObject { ["amount"] = Number(amount), ["currency"] = currency });
    }

    [Test]
    public void TheGoals_Are1To20_AndAnIdStandsOnce()
    {
        Errors(With(body => body["goals"]!["items"] = Repeat(20, Goal))).ShouldBeEmpty();
        foreach (var items in new[] { null, new JsonArray(), Repeat(21, Goal) })
        {
            Errors(With(body => body["goals"]!["items"] = items)).ShouldBe([("Goals", "Goals must hold 1 to 20 goals.")]);
        }

        var id = Guid.NewGuid();
        Errors(With(body => body["goals"]!["items"] = Repeat(2, () =>
        {
            var goal = Goal();
            goal["id"] = id;
            return goal;
        }))).ShouldBe([("Goals", "Id of a goal must be a goal of this fact find, and at most once.")]);
    }

    [Test]
    public void TheCommand_PrintsItsCustomer_AndNoValue()
    {
        var customer = Guid.NewGuid();
        var command = Body().Deserialize<SaveCustomerFactFindCommand>(JsonSerializerOptions.Web)!;
        command.Path = customer;

        command.ToString().ShouldBe($"SaveCustomerFactFindCommand {{ CustomerId = {customer} }}");
    }

    private static JsonObject Body() => new()
    {
        ["situation"] = new JsonObject
        {
            ["statedOn"] = "2026-12-23",
            ["lines"] = new JsonArray(Line()),
            ["savingsPerYear"] = new JsonObject { ["amount"] = 6000, ["currency"] = "NZD" },
            ["note"] = "Single, no dependants."
        },
        ["needs"] = new JsonObject { ["statedOn"] = "2026-12-28", ["text"] = "Invested for the long term." },
        ["experience"] = new JsonObject { ["statedOn"] = "2026-12-23", ["text"] = "A growth fund." },
        ["goals"] = new JsonObject { ["statedOn"] = "2026-12-28", ["items"] = new JsonArray(Goal()) },
        ["rowVersion"] = null
    };

    private static JsonObject Line() =>
        new() { ["kind"] = "Income", ["name"] = "Salary", ["amount"] = 95000, ["currency"] = "NZD" };

    private static JsonObject Goal() => new()
    {
        ["name"] = "Retire at 65", ["amount"] = null, ["targetDate"] = "2051-06-30", ["importance"] = "Essential"
    };

    private static JsonObject With(Action<JsonObject> change)
    {
        var body = Body();
        change(body);
        return body;
    }

    private static JsonArray Repeat(int count, Func<JsonObject> entry) =>
        new(Enumerable.Range(0, count).Select(_ => (JsonNode?)entry()).ToArray());

    private static JsonNode? Number(string? amount) => amount is null ? null : JsonNode.Parse(amount);

    private static List<(string Key, string Message)> Errors(JsonObject body)
    {
        var command = body.Deserialize<SaveCustomerFactFindCommand>(JsonSerializerOptions.Web)!;
        return new SaveCustomerFactFindCommandValidator(new Catalog(), new FixedTime(Now)).Validate(command).Errors
            .Select(error => (error.PropertyName, error.ErrorMessage))
            .ToList();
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

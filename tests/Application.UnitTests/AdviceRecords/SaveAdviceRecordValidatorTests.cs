using System.Text.Json;
using System.Text.Json.Nodes;
using FluentValidation;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.AdviceRecords;

/// <summary>Advice-records R10, R18, R19: what the validators add to the shape: the day with the clock, and the row
/// version.</summary>
public class SaveAdviceRecordValidatorTests
{
    private const string ExplainedOnMessage = "Scope.ExplainedOn must be a date from 1900-01-01 to the day after the current UTC day.";

    private static readonly FixedTime Time = new(new DateTimeOffset(2026, 12, 28, 23, 0, 0, TimeSpan.Zero));

    [TestCase("1900-01-01")]
    [TestCase("2026-12-28")]
    [TestCase("2026-12-29")]
    public void AnExplainedDay_UpToTheDayAfterTheCurrentUtcDay_IsTaken(string day)
    {
        Errors(Open(day)).ShouldBeEmpty();
        Errors(Save(day)).ShouldBeEmpty();
    }

    [TestCase("2026-12-30")]
    [TestCase("1899-12-31")]
    [TestCase("28/12/2026")]
    [TestCase("")]
    public void AnotherDay_IsRefusedOnce(string day)
    {
        Errors(Open(day)).ShouldBe([("Scope", ExplainedOnMessage)]);
        Errors(Save(day)).ShouldBe([("Scope", ExplainedOnMessage)]);
    }

    [Test]
    public void AShapeThatIsRefused_IsReportedByBoth()
    {
        var body = new JsonObject { ["recommendations"] = new JsonArray(new JsonObject { ["action"] = "Buy" }, null) };
        (string, string)[] expected =
        [
            ("Title", "Title is required and must be at most 100 characters."),
            ("Recommendations", "Action of a recommendation is required and must be Assign, Keep, Change or Remove.")
        ];

        Errors(body.Deserialize<OpenAdviceRecordCommand>(JsonSerializerOptions.Web)!).ShouldBe(expected);
        body["rowVersion"] = "AAAAAAAAAAE=";
        Errors(body.Deserialize<SaveAdviceRecordCommand>(JsonSerializerOptions.Web)!).ShouldBe(expected);
    }

    /// <summary>Goal-projections R28: a projection needs an enabled currency, and is taken without regard to case.</summary>
    [Test]
    public void AProjection_IsCheckedByBoth_WithTheCatalog()
    {
        const string Message = "Currency of a projection is required and must be an enabled currency of the catalog.";
        foreach (var (currency, taken) in new[] { ("NZD", true), (" nzd ", true), ("JPY", false), ("XXX", false), (null, false) })
        {
            var body = new JsonObject
            {
                ["title"] = "T",
                ["rowVersion"] = "AAAAAAAAAAE=",
                ["projections"] = new JsonArray(new JsonObject
                {
                    ["goalId"] = Guid.NewGuid(), ["currency"] = currency, ["otherAmount"] = 1, ["returnProfile"] = "Growth"
                })
            };
            (string, string)[] expected = taken ? [] : [("Projections", Message)];

            Errors(body.Deserialize<SaveAdviceRecordCommand>(JsonSerializerOptions.Web)!).ShouldBe(expected, currency);
            body.Remove("rowVersion");
            Errors(body.Deserialize<OpenAdviceRecordCommand>(JsonSerializerOptions.Web)!).ShouldBe(expected, currency);
        }

        Errors(new OpenAdviceRecordCommand { Title = "T", Projections = [null] }).ShouldNotBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    public void ASaveAndADiscard_NeedARowVersion(string? rowVersion)
    {
        Errors(new SaveAdviceRecordCommand { Title = "T", RowVersion = rowVersion }).ShouldBe([("RowVersion", "RowVersion is required.")]);
        new DiscardAdviceRecordCommandValidator().Validate(new DiscardAdviceRecordCommand { RowVersion = rowVersion })
            .Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ShouldBe([("RowVersion", "RowVersion is required.")]);
    }

    [TestCase("1900-01-01")]
    [TestCase("2026-12-29")]
    public void AGivenDay_UpToTheDayAfterTheCurrentUtcDay_IsTaken(string day) => GiveErrors(day, "VideoCall").ShouldBeEmpty();

    [TestCase(null)]
    [TestCase("1899-12-31")]
    [TestCase("2026-12-30")]
    [TestCase("tomorrow")]
    public void AnotherGivenDay_IsRefused(string? day) => GiveErrors(day, "Email").ShouldBe(
    [
        ("GivenOn", "GivenOn is required and must be a date from the day the nature and scope was explained to the day after the current UTC day.")
    ]);

    [TestCase(null)]
    [TestCase("email")]
    [TestCase("3")]
    [TestCase("Pigeon")]
    public void AChannel_IsOneOfTheSixNames(string? channel) => GiveErrors("2026-12-28", channel).ShouldBe(
        [("Channel", "Channel is required and must be InPerson, Phone, VideoCall, Email, Post or Other.")]);

    private static (string, string)[] GiveErrors(string? givenOn, string? channel) => Errors(
        new GiveAdviceRecordCommandValidator(Time),
        new GiveAdviceRecordCommand { GivenOn = givenOn, Channel = channel, RowVersion = "AAAAAAAAAAE=" });

    [Test]
    public void ADecision_NamesEachFieldItLacks()
    {
        DecisionErrors(null, null, null, null, null).ShouldBe(
        [
            ("Outcome", "Outcome is required and must be Accepted, Declined or AcceptedInPart."),
            ("DecidedOn", DecidedOnMessage),
            ("Channel", "Channel is required and must be InPerson, Phone, VideoCall, Email, Post or Other."),
            ("Understanding", "Understanding is required and must be at most 2000 characters.")
        ], ignoreOrder: true);
        DecisionErrors("AcceptedInPart", "2026-12-28", "Phone", "Said it back.", null)
            .ShouldBe([("Note", "Note is required for AcceptedInPart and must be at most 2000 characters.")]);
        DecisionErrors("Accepted", "2026-12-29", "Phone", "Said it back.", null).ShouldBeEmpty();
        DecisionErrors("Accepted", "2026-12-30", "Phone", "Said it back.", null).ShouldBe([("DecidedOn", DecidedOnMessage)]);
        DecisionErrors("accepted", "2026-12-28", "Phone", "Said it back.", null).Select(error => error.Item1).ShouldBe(["Outcome"]);
    }

    [Test]
    public void AWithdrawal_NeedsANoteOf1000CharactersAtMost()
    {
        foreach (var note in new[] { null, " ", new string('x', 1001) })
        {
            WithdrawalErrors(note).ShouldBe([("Note", "Note is required and must be at most 1000 characters.")]);
        }

        WithdrawalErrors(new string('x', 1000)).ShouldBeEmpty();

        static (string, string)[] WithdrawalErrors(string? note) => Errors(
            new WithdrawAdviceRecordCommandValidator(), new WithdrawAdviceRecordCommand { Note = note, RowVersion = "AAAAAAAAAAE=" });
    }

    private const string DecidedOnMessage =
        "DecidedOn is required and must be a date from the day the advice was given to the day after the current UTC day.";

    private static (string, string)[] DecisionErrors(
        string? outcome, string? decidedOn, string? channel, string? understanding, string? note) => Errors(
        new RecordAdviceDecisionCommandValidator(Time),
        new RecordAdviceDecisionCommand
        {
            Outcome = outcome, DecidedOn = decidedOn, Channel = channel, Understanding = understanding, Note = note,
            RowVersion = "AAAAAAAAAAE="
        });

    private static OpenAdviceRecordCommand Open(string day) => new() { Title = "T", Scope = new AdviceScopeBody { ExplainedOn = day } };

    private static SaveAdviceRecordCommand Save(string day) =>
        new() { Title = "T", RowVersion = "AAAAAAAAAAE=", Scope = new AdviceScopeBody { ExplainedOn = day } };

    private static (string, string)[] Errors(OpenAdviceRecordCommand command) => Errors(new OpenAdviceRecordCommandValidator(Time, new Catalog()), command);

    private static (string, string)[] Errors(SaveAdviceRecordCommand command) => Errors(new SaveAdviceRecordCommandValidator(Time, new Catalog()), command);

    private static (string, string)[] Errors<T>(IValidator<T> validator, T command) =>
        validator.Validate(command).Errors.Select(error => (error.PropertyName, error.ErrorMessage)).ToArray();

    /// <summary>NZD is enabled; JPY is in the catalog and disabled.</summary>
    private sealed class Catalog : ICurrencyCatalog
    {
        private static readonly Currency[] Currencies =
        [
            Currency.Create("NZD", "New Zealand Dollar", 2), Currency.Create("JPY", "Japanese Yen", 0, isActive: false)
        ];

        public Currency? TryGet(string code) => Currencies.FirstOrDefault(currency => currency.Code == code);

        public IReadOnlyList<Currency> List(bool enabledOnly = false) =>
            Currencies.Where(currency => !enabledOnly || currency.IsActive).ToList();

        public bool IsActive(string code) => TryGet(code)?.IsActive == true;

        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

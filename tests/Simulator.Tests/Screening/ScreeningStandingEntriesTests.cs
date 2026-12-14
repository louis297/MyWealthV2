using System.Net;
using MyWealthV2.Simulator.Tests.Control;
using MyWealthV2.Simulator.Tests.Hosting;

namespace MyWealthV2.Simulator.Tests.Screening;

/// <summary>Due-diligence-screening R48, R53: standing list entries, added when the world is created and after every
/// reset; a bad entry stops the host.</summary>
public class ScreeningStandingEntriesTests
{
    private static readonly Dictionary<string, string?> Standing = new()
    {
        ["Simulator:Screening:StandingEntries:0:Kind"] = "PoliticallyExposedPerson",
        ["Simulator:Screening:StandingEntries:0:FamilyName"] = "Exampleton",
        ["Simulator:Screening:StandingEntries:0:FirstName"] = "Pat",
        ["Simulator:Screening:StandingEntries:0:DateOfBirth"] = "1958-02-11",
        ["Simulator:Screening:StandingEntries:0:ListName"] = "Sample list of prominent public functions",
        ["Simulator:Screening:StandingEntries:0:Detail"] = "Sample entry: an invented former minister.",
        ["Simulator:Screening:StandingEntries:1:Kind"] = "Sanctions",
        ["Simulator:Screening:StandingEntries:1:FamilyName"] = "Samplestone",
        ["Simulator:Screening:StandingEntries:1:Country"] = "NZ",
        ["Simulator:Screening:StandingEntries:1:ListName"] = "Sample consolidated list"
    };

    [Test]
    public async Task AReset_AddsTheStandingEntriesAgain()
    {
        using var factory = new SimulatorFactory(settings: Standing);
        using var control = factory.SessionClient();
        using var party = factory.PartyClient();
        (await control.PostJsonAsync("/control/reset", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var entries = (await ScreeningHttp.GetAsync(control, "/control/screening/entries")).GetProperty("items").EnumerateArray().ToArray();

        entries.Select(entry => (entry.GetProperty("kind").GetString(), entry.GetProperty("familyName").GetString()))
            .ShouldBe([("PoliticallyExposedPerson", "Exampleton"), ("Sanctions", "Samplestone")], ignoreOrder: true);
        var answer = await ScreeningHttp.CheckOkAsync(party,
            ScreeningHttp.Check(firstName: "Pat", familyName: "Exampleton", dateOfBirth: "1958-02-11"));
        answer.GetProperty("hits").EnumerateArray().Single().GetProperty("score").GetInt32().ShouldBe(100);
    }

    [TestCase("Kind", "AdverseMedia")]
    [TestCase("FamilyName", "")]
    [TestCase("ListName", "")]
    [TestCase("DateOfBirth", "11/02/1958")]
    [TestCase("Country", "nz")]
    public void ABadEntry_StopsTheHostBeforeItListens(string field, string value)
    {
        var settings = new Dictionary<string, string?>(Standing)
        {
            [$"Simulator:Screening:StandingEntries:0:{field}"] = value
        };

        using var host = new SimulatorFactory(settings: settings);

        Should.Throw<Exception>(() => host.Server).ToString().ShouldContain("Simulator:Screening:StandingEntries");
    }
}

using System.Net;
using MyWealthV2.Simulator.Tests.Control;
using MyWealthV2.Simulator.Tests.Hosting;

namespace MyWealthV2.Simulator.Tests.IdentityChecks;

/// <summary>Due-diligence-identity-checks R37, R43: standing records, added when the world is created and after every
/// reset; a bad entry stops the host.</summary>
public class IdentityCheckStandingRecordsTests
{
    private static readonly Dictionary<string, string?> Standing = new()
    {
        ["Simulator:IdentityChecks:StandingRecords:0:Source"] = "Sample passport register",
        ["Simulator:IdentityChecks:StandingRecords:0:FamilyName"] = "Exampleby",
        ["Simulator:IdentityChecks:StandingRecords:0:FirstName"] = "Robin",
        ["Simulator:IdentityChecks:StandingRecords:0:DateOfBirth"] = "1975-04-09",
        ["Simulator:IdentityChecks:StandingRecords:0:DocumentType"] = "Passport",
        ["Simulator:IdentityChecks:StandingRecords:0:IssuingCountry"] = "NZ",
        ["Simulator:IdentityChecks:StandingRecords:0:DocumentNumber"] = "EX123456",
        ["Simulator:IdentityChecks:StandingRecords:1:Source"] = "Sample credit file",
        ["Simulator:IdentityChecks:StandingRecords:1:FamilyName"] = "Exampleby",
        ["Simulator:IdentityChecks:StandingRecords:1:FirstName"] = "Robin",
        ["Simulator:IdentityChecks:StandingRecords:1:DateOfBirth"] = "1975-04-09",
        ["Simulator:IdentityChecks:StandingRecords:1:Detail"] = "Sample entry: an invented person."
    };

    [Test]
    public async Task AReset_AddsTheStandingRecordsAgain()
    {
        using var factory = new SimulatorFactory(settings: Standing);
        using var control = factory.SessionClient();
        using var party = factory.PartyClient();
        (await control.PostJsonAsync("/control/reset", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var records = (await IdentityCheckHttp.GetAsync(control, "/control/identity-checks/records")).GetProperty("items")
            .EnumerateArray().ToArray();

        records.Select(record => record.GetProperty("source").GetString())
            .ShouldBe(["Sample passport register", "Sample credit file"], ignoreOrder: true);
        var answer = await IdentityCheckHttp.CheckOkAsync(party, IdentityCheckHttp.Check(
            firstName: "Robin", familyName: "Exampleby", dateOfBirth: "1975-04-09",
            document: IdentityCheckHttp.Passport("EX123456")));
        IdentityCheckHttp.Result(answer, "Sample passport register").ShouldBe(("Matched", "Matched", "Matched", null));
        IdentityCheckHttp.Result(answer, "Sample credit file").ShouldBe(("Matched", "Matched", "NotChecked", "Sample entry: an invented person."));
    }

    [TestCase("Source", "")]
    [TestCase("FamilyName", "")]
    [TestCase("DateOfBirth", "")]
    [TestCase("DateOfBirth", "09/04/1975")]
    [TestCase("IssuingCountry", "nz")]
    [TestCase("DocumentNumber", "")]
    public void ABadRecord_StopsTheHostBeforeItListens(string field, string value)
    {
        var settings = new Dictionary<string, string?>(Standing)
        {
            [$"Simulator:IdentityChecks:StandingRecords:0:{field}"] = value
        };

        using var host = new SimulatorFactory(settings: settings);

        Should.Throw<Exception>(() => host.Server).ToString().ShouldContain("Simulator:IdentityChecks:StandingRecords");
    }
}

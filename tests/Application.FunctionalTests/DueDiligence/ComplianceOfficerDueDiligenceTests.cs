using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Compliance-role R8, R10, R19: an officer prepares a record and does not decide what they submitted; decides,
/// screens, restricts, closes a review with a no-update decision and makes a file, as a holder of the compliance
/// permissions.</summary>
[Parallelizable]
public class ComplianceOfficerDueDiligenceTests : TestBase
{
    private const string Officer = "Morgan Reid";

    [Test]
    public async Task AnOfficer_PreparesAndSubmits_AndAnotherPersonDecides()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        var customer = world.OtherCustomer.PublicId;

        var party = await EvidenceHttp.RecordAsync(officer, customer);
        var passport = await EvidenceHttp.AddDocumentAsync(officer, customer, party);
        await EvidenceHttp.AddVerificationAsync(officer, customer, party, EvidenceHttp.InPerson(passport));
        await DecisionHttp.SubmitAsync(officer, customer);

        (await DecisionHttp.ErrorsAtAsync(await DecisionHttp.PostAsync(officer, customer, "approve", DecisionHttp.ApproveBody()), "Status"))
            .ShouldBe([DueDiligenceRecord.FourEyesMessage]);

        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);
        (await DecisionHttp.StoredRecordAsync(customer))!.ApprovedSubmission!.SubmittedByName.ShouldBe(Officer);
    }

    [Test]
    public async Task AnOfficer_DecidesWhatAnAdviserSubmitted_AndReadsTheRatingAndTheReadsOfACopy()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        var customer = world.Customer.PublicId;
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);

        await DecisionHttp.ApproveAsync(officer, customer, rating: "Low");

        var record = await DueDiligenceHttp.GetAsync(officer, customer);
        var decision = record.GetProperty("approved").GetProperty("decision");
        decision.GetProperty("riskRating").GetProperty("name").GetString().ShouldBe("Low");
        (await DecisionHttp.StoredRecordAsync(customer))!.ApprovedSubmission!.DecidedByName.ShouldBe(Officer);

        var document = EvidenceHttp.Documents(await EvidenceHttp.GetEvidenceAsync(officer, customer)).First().GetProperty("id").GetGuid();
        (await DueDiligenceHttp.Send(HttpMethod.Get, EvidenceHttp.ReadsPath(customer, document), officer))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AnOfficer_DeclinesARecord()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await DecisionHttp.DeclineAsync(officer, world.Customer.PublicId);

        (await DecisionHttp.StoredRecordAsync(world.Customer.PublicId))!.Status.ShouldBe(DueDiligenceSubmissionStatus.Declined);
    }

    [Test]
    public async Task AnOfficer_ApprovesAtTheEnhancedLevel()
    {
        var enhanced = await EnhancedHttp.PreparedWorldAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(enhanced.World.Tenant, Officer);
        var customer = enhanced.World.Customer.PublicId;
        await TaxProfileHttp.SetAsync(enhanced.World.TenantAdmin.AccessToken, customer, "Overseas", true, null);
        await EnhancedHttp.VerifyAddressAndSourcesAsync(enhanced);
        await DecisionHttp.SubmitAsync(enhanced.World.AdviserToken.AccessToken, customer);

        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(officer, customer, "approve", EnhancedHttp.ApproveBody()));

        (await DueDiligenceHttp.GetAsync(officer, customer)).GetProperty("approved").GetProperty("decision")
            .GetProperty("level").GetString().ShouldBe("Enhanced");
    }

    [Test]
    public async Task AnOfficer_ClosesAReviewReason_WithANoUpdateDecision()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        var customer = world.Customer.PublicId;
        var reason = await ReviewHttp.RaiseAsync(officer, customer);

        var response = await DueDiligenceHttp.Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), officer,
            new { reasons = new[] { reason }, note = "Particulars confirmed with the customer by phone." });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await ReviewHttp.ReasonsAsync(officer, customer)).ShouldHaveSingleItem()
            .GetProperty("closed").GetProperty("by").GetProperty("name").GetString().ShouldBe(Officer);
    }

    [Test]
    public async Task AnOfficer_MarksAMatchOnASanctionsList_AndTheRestrictionIsSetInTheirName()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(officer, customer, party,
            [ScreeningHttp.Entry("Sanctions", "Jordan Fixture", "Sample consolidated list", "Sample entry: designated.")]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(officer, customer)).Single().GetProperty("id").GetGuid();

        await DecisionHttp.ShouldBeNoContent(await ActAsync(officer, customer, hit, "match"));

        (await RestrictionsAsync(officer, customer)).ShouldHaveSingleItem()
            .GetProperty("setBy").GetProperty("name").GetString().ShouldBe(Officer);
    }

    [Test]
    public async Task NotAMatch_ProposedByOneOfficer_IsConfirmedByASecond()
    {
        var (world, party) = await EvidenceHttp.RecordedWorldAsync();
        var (_, morgan) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        var (_, sam) = await ComplianceFixture.OfficerAsync(world.Tenant, "Sam Okafor");
        var customer = world.Customer.PublicId;
        await ScreeningHttp.OwnSearchAsync(morgan, customer, party, [ScreeningHttp.Entry()]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(morgan, customer)).Single().GetProperty("id").GetGuid();

        await DecisionHttp.ShouldBeNoContent(await ActAsync(morgan, customer, hit, "dismiss"));
        (await DecisionHttp.ErrorsAtAsync(await ActAsync(morgan, customer, hit, "confirm", null), "Status"))
            .ShouldBe(["A hit must be confirmed as not a match by someone other than the person who proposed it."]);
        await DecisionHttp.ShouldBeNoContent(await ActAsync(sam, customer, hit, "confirm", null));

        ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(morgan, customer)).Single()
            .GetProperty("status").GetString().ShouldBe("NotAMatch");
    }

    [Test]
    public async Task AnOfficer_RestrictsAndLifts_AndMakesAFile()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);
        var customer = world.OtherCustomer.PublicId;

        var restriction = await RestrictionHttp.RestrictAsync(officer, customer);
        await RestrictionHttp.LiftAsync(officer, customer, restriction);
        var lifted = (await RestrictionsAsync(officer, customer)).ShouldHaveSingleItem();
        lifted.GetProperty("lifted").GetProperty("by").GetProperty("name").GetString().ShouldBe(Officer);

        var file = await FileHttp.MakeAsync(officer, customer);
        file.StatusCode.ShouldBe(HttpStatusCode.OK, await file.Content.ReadAsStringAsync());
        (await FileHttp.ExportsAsync(officer, customer)).ShouldHaveSingleItem();
    }

    [Test]
    public async Task ACustomerOfAnotherTenant_Returns404OnTheRoutesOfTheSet()
    {
        var world = await NominatedWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Co", "south-co");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant, Officer);

        foreach (var customer in new[] { other.Customer.PublicId, Guid.NewGuid() })
        {
            var approve = DecisionHttp.ApproveBody();
            approve["rowVersion"] = "AAAAAAAAAAA=";
            (await DueDiligenceHttp.Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "approve"), officer, approve))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await DueDiligenceHttp.Send(HttpMethod.Get, RestrictionHttp.Path(customer), officer))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await DueDiligenceHttp.Send(HttpMethod.Get, ScreeningHttp.ScreeningPath(customer), officer))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await FileHttp.MakeAsync(officer, customer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    private static async Task<HttpResponseMessage> ActAsync(
        string token, Guid customer, Guid hit, string action, string? note = "The entry is our customer.")
    {
        var item = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(token, customer))
            .Single(entry => entry.GetProperty("id").GetGuid() == hit);
        return await DueDiligenceHttp.Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hit, action), token,
            new { note, rowVersion = item.GetProperty("rowVersion").GetString() });
    }

    private static async Task<JsonElement[]> RestrictionsAsync(string token, Guid customer) =>
        (await EvidenceHttp.ReadAsync(await DueDiligenceHttp.Send(HttpMethod.Get, RestrictionHttp.Path(customer), token)))
        .GetProperty("items").EnumerateArray().ToArray();
}

using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EnhancedHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-enhanced R1, R5, R16 to R19, R27 to R32, R35: the submit and the decision of a record at the
/// enhanced level.</summary>
[Parallelizable]
public class EnhancedDecisionTests : TestBase
{
    [Test]
    public async Task ARecordAtTheEnhancedLevel_IsNotReady_UntilTheAddressAndBothSourcesAreVerified()
    {
        var enhanced = await PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;

        var item = await DueDiligenceHttp.GetAsync(token, customer);
        DueDiligenceHttp.Missing(item).ShouldBeEmpty();
        item.GetProperty("ready").GetBoolean().ShouldBeFalse();
        (await UnverifiedAsync(token, customer)).ShouldBe(["Address", "SourceOfWealth", "SourceOfFunds"]);
        var refused = await DecisionHttp.PostAsync(token, customer, "submit");
        (await EvidenceHttp.CodeAsync(refused)).ShouldBe("due_diligence_not_ready");

        await VerifyAddressAndSourcesAsync(enhanced);

        (await UnverifiedAsync(token, customer)).ShouldBeEmpty();
        (await DueDiligenceHttp.GetAsync(token, customer)).GetProperty("ready").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task AnExaminedSourceThatIsNotStated_IsMissing_AndTheRecordIsNotSubmitted()
    {
        var enhanced = await PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;
        await VerifyAddressAndSourcesAsync(enhanced);
        var withoutWealth = Body();
        DueDiligenceHttp.RelationshipOf(withoutWealth)["sourceOfWealth"] = null;
        await DueDiligenceHttp.SaveAsync(token, customer, withoutWealth);

        var item = await DueDiligenceHttp.GetAsync(token, customer);
        DueDiligenceHttp.Missing(item).ShouldBe(["SourceOfWealth"]);
        (await UnverifiedAsync(token, customer)).ShouldBe(["SourceOfWealth"]);
        (await EvidenceHttp.CodeAsync(await DecisionHttp.PostAsync(token, customer, "submit"))).ShouldBe("due_diligence_not_ready");
    }

    [Test]
    public async Task ASourceWhoseTextChanged_IsNotCovered_AndTheRecordIsNotSubmitted()
    {
        var enhanced = await PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;
        await VerifyAddressAndSourcesAsync(enhanced);
        var corrected = Body();
        DueDiligenceHttp.RelationshipOf(corrected)["sourceOfFunds"] = DueDiligenceHttp.SourceOfFunds + " ";
        DueDiligenceHttp.RelationshipOf(corrected)["sourceOfWealth"] = SourceOfWealth.Replace("Sydney", "Melbourne", StringComparison.Ordinal);
        await DueDiligenceHttp.SaveAsync(token, customer, corrected);

        (await UnverifiedAsync(token, customer)).ShouldBe(["SourceOfWealth"]);
        (await EvidenceHttp.CodeAsync(await DecisionHttp.PostAsync(token, customer, "submit"))).ShouldBe("due_diligence_not_ready");
    }

    [Test]
    public async Task ASubmissionAtTheEnhancedLevel_RestsOnTheVerificationsOfTheNameTheAddressAndTheSources()
    {
        var enhanced = await PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;
        var (address, sources) = await VerifyAddressAndSourcesAsync(enhanced);

        await DecisionHttp.SubmitAsync(token, customer);

        var submission = await EvidenceHttp.ReadAsync(
            await DueDiligenceHttp.Send(HttpMethod.Get, $"{DecisionHttp.SubmissionsPath(customer)}/1", token));
        submission.GetProperty("restsOn").EnumerateArray().Select(id => id.GetGuid())
            .ShouldBe([enhanced.Identity, address, sources], ignoreOrder: true);
        Level(submission).ShouldBe("Enhanced");
    }

    [Test]
    public async Task OnlyTheExaminedSource_IsAskedFor()
    {
        var enhanced = await PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;
        var fundsOnly = Body();
        fundsOnly["enhanced"] = EnhancedPart("SourceOfFunds");
        DueDiligenceHttp.RelationshipOf(fundsOnly)["sourceOfWealth"] = null;
        await DueDiligenceHttp.SaveAsync(token, customer, fundsOnly);

        DueDiligenceHttp.Missing(await DueDiligenceHttp.GetAsync(token, customer)).ShouldBeEmpty();
        (await UnverifiedAsync(token, customer)).ShouldBe(["Address", "SourceOfFunds"]);
    }

    [Test]
    public async Task BackAtTheStandardLevel_NothingMoreIsAskedFor()
    {
        var enhanced = await PreparedWorldAsync();
        var token = enhanced.World.AdviserToken.AccessToken;
        var customer = enhanced.World.Customer.PublicId;

        await DueDiligenceHttp.SaveAsync(token, customer, Body(enhanced: false));

        (await UnverifiedAsync(token, customer)).ShouldBeEmpty();
        var item = await DueDiligenceHttp.GetAsync(token, customer);
        item.GetProperty("ready").GetBoolean().ShouldBeTrue();
        item.GetProperty("enhanced").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    private const string LevelOfStandardMessage = "Level must be Standard, the level the record was prepared at.";
    private const string LevelOfEnhancedMessage = "Level must be Enhanced, the level the record was prepared at.";
    private const string RequiresEnhancedMessage =
        "This risk rating needs the level Enhanced. Return the record so that it is prepared at that level.";

    [Test]
    public async Task ASubmissionAtTheEnhancedLevel_IsApprovedAtThatLevel_AndKeepsTheIndicatorsThatWereShown()
    {
        var enhanced = await PreparedWorldAsync();
        var customer = enhanced.World.Customer.PublicId;
        var admin = enhanced.World.TenantAdmin.AccessToken;
        await TaxProfileHttp.SetAsync(admin, customer, "Overseas", true, null);
        await VerifyAddressAndSourcesAsync(enhanced);
        await DecisionHttp.SubmitAsync(enhanced.World.AdviserToken.AccessToken, customer);

        var standard = await DecisionHttp.PostAsync(admin, customer, "approve", ApproveBody(level: "Standard"));
        (await DecisionHttp.ErrorsAtAsync(standard, "Level")).ShouldBe([LevelOfEnhancedMessage]);

        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(admin, customer, "approve", ApproveBody()));

        var item = await DueDiligenceHttp.GetAsync(admin, customer);
        item.GetProperty("status").GetString().ShouldBe("Approved");
        var decision = item.GetProperty("approved").GetProperty("decision");
        decision.GetProperty("level").GetString().ShouldBe("Enhanced");
        Names(decision.GetProperty("indicators")).ShouldBe(["TaxResidencyOverseas"]);
        decision.GetProperty("riskRating").GetProperty("name").GetString().ShouldBe("High");
        var line = (await SubmissionsAsync(admin, customer)).Single();
        Level(line).ShouldBe("Enhanced");
        line.GetProperty("decision").GetProperty("level").GetString().ShouldBe("Enhanced");
    }

    [Test]
    public async Task ASubmissionAtTheStandardLevel_IsNotApprovedAtTheEnhancedLevel()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        var response = await DecisionHttp.PostAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", ApproveBody());

        (await DecisionHttp.ErrorsAtAsync(response, "Level")).ShouldBe([LevelOfStandardMessage]);
        (await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).GetProperty("status").GetString()
            .ShouldBe("Submitted");
    }

    [Test]
    public async Task ARatingThatNeedsTheEnhancedLevel_IsRefusedAtTheStandardLevel_UntilTheListClearsTheFlag()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.Customer.PublicId;
        var admin = world.TenantAdmin.AccessToken;
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);

        var refused = await DecisionHttp.PostAsync(admin, customer, "approve", ApproveBody(level: "Standard"));
        (await DecisionHttp.ErrorsAtAsync(refused, "Level")).ShouldBe([RequiresEnhancedMessage]);

        await DueDiligenceIndicatorsTests.ClearTheFlagOfHighAsync(world);
        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(admin, customer, "approve", ApproveBody(level: "Standard")));
    }

    [Test]
    public async Task AnyRating_IsTakenAtTheEnhancedLevel()
    {
        var enhanced = await SubmittedWorldAsync();

        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(
            enhanced.World.TenantAdmin.AccessToken, enhanced.World.Customer.PublicId, "approve", ApproveBody(rating: "Low")));
    }

    [Test]
    public async Task TheAdviser_TheCustomer_AndASystemAdmin_Return403_AndNoBearer_401()
    {
        var enhanced = await SubmittedWorldAsync();
        var customer = enhanced.World.Customer.PublicId;
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var body = ApproveBody();
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(await DueDiligenceHttp.GetAsync(enhanced.World.TenantAdmin.AccessToken, customer));

        foreach (var token in new[] { enhanced.World.AdviserToken.AccessToken, enhanced.World.CustomerToken.AccessToken, system })
        {
            (await DueDiligenceHttp.Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "approve"), token, body)).StatusCode
                .ShouldBe(HttpStatusCode.Forbidden);
        }

        (await DueDiligenceHttp.Send(HttpMethod.Post, DecisionHttp.ActionPath(customer, "approve"), null, body)).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await DueDiligenceHttp.GetAsync(enhanced.World.TenantAdmin.AccessToken, customer)).GetProperty("status").GetString()
            .ShouldBe("Submitted");
    }

    [Test]
    public async Task TheOtherTenantsTenantAdmin_Returns404()
    {
        var enhanced = await SubmittedWorldAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var body = ApproveBody();
        body["rowVersion"] = DueDiligenceHttp.RowVersionOf(
            await DueDiligenceHttp.GetAsync(enhanced.World.TenantAdmin.AccessToken, enhanced.World.Customer.PublicId));

        (await DueDiligenceHttp.Send(HttpMethod.Post, DecisionHttp.ActionPath(enhanced.World.Customer.PublicId, "approve"),
            south.TenantAdmin.AccessToken, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheFourEyesRule_HoldsAtTheEnhancedLevel()
    {
        var enhanced = await PreparedWorldAsync();
        var customer = enhanced.World.Customer.PublicId;
        var tess = enhanced.World.TenantAdmin.AccessToken;
        await VerifyAddressAndSourcesAsync(enhanced);
        await DecisionHttp.SubmitAsync(tess, customer);

        (await EvidenceHttp.ErrorKeysAsync(await DecisionHttp.PostAsync(tess, customer, "approve", ApproveBody()))).ShouldBe(["Status"]);
        await DecisionHttp.ShouldBeNoContent(
            await DecisionHttp.PostAsync(enhanced.World.SecondTenantAdmin.AccessToken, customer, "approve", ApproveBody()));
    }

    [Test]
    public async Task TheIndicatorsOfADecision_DoNotChange_WhenTheAddressChangesLater_AndTheAdviserReadsNoHighRiskRating()
    {
        var enhanced = await SubmittedWorldAsync();
        var customer = enhanced.World.Customer.PublicId;
        var admin = enhanced.World.TenantAdmin.AccessToken;
        var adviser = enhanced.World.AdviserToken.AccessToken;
        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(admin, customer, "approve", ApproveBody()));

        await DecisionHttp.StartAsync(adviser, customer);
        var abroad = Body();
        DueDiligenceHttp.AddressOf(abroad)["lines"] = new List<object?> { "1 Example Street", "Sydney NSW 2000" };
        DueDiligenceHttp.AddressOf(abroad)["country"] = "AU";
        await DueDiligenceHttp.SaveAsync(adviser, customer, abroad);
        await EvidenceHttp.AddVerificationAsync(adviser, customer, enhanced.Party, AddressVerification(enhanced.Bill));
        await DecisionHttp.SubmitAsync(adviser, customer);
        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(admin, customer, "decline", new() { ["note"] = "Moved abroad." }));

        var item = await DueDiligenceHttp.GetAsync(admin, customer);
        Names(item.GetProperty("approved").GetProperty("decision").GetProperty("indicators")).ShouldBeEmpty();
        Names(item.GetProperty("submission").GetProperty("decision").GetProperty("indicators"))
            .ShouldBe(["AddressOverseas", "HighRiskRating"]);
        Names(item.GetProperty("indicators")).ShouldBe(["AddressOverseas", "HighRiskRating"]);

        var read = await DueDiligenceHttp.GetAsync(adviser, customer);
        Names(read.GetProperty("submission").GetProperty("decision").GetProperty("indicators")).ShouldBe(["AddressOverseas"]);
        Names(read.GetProperty("indicators")).ShouldBe(["AddressOverseas"]);
    }

    [Test]
    public async Task ACustodialAccount_OpensAfterAnApprovalAtTheEnhancedLevel()
    {
        var enhanced = await SubmittedWorldAsync();
        var customer = enhanced.World.Customer.PublicId;
        await DecisionHttp.ShouldBeNoContent(
            await DecisionHttp.PostAsync(enhanced.World.TenantAdmin.AccessToken, customer, "approve", ApproveBody()));

        (await CustodialHttp.OpenCustodialAsync(enhanced.World.AdviserToken.AccessToken, customer)).ShouldNotBe(Guid.Empty);

        (await DecisionHttp.StoredRecordAsync(customer))!.ApprovedSubmission!.Level.ShouldBe(DueDiligenceLevel.Enhanced);
    }

    [Test]
    public async Task ADecisionFromBeforeTheSlice_ReadsNoIndicators()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);

        var decision = (await DueDiligenceHttp.GetAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .GetProperty("approved").GetProperty("decision");

        decision.GetProperty("indicators").ValueKind.ShouldBe(JsonValueKind.Null);
        decision.GetProperty("level").GetString().ShouldBe("Standard");
    }

    private static async Task<JsonElement[]> SubmissionsAsync(string token, Guid customerId)
    {
        var page = await EvidenceHttp.ReadAsync(
            await DueDiligenceHttp.Send(HttpMethod.Get, DecisionHttp.SubmissionsPath(customerId), token));
        return page.GetProperty("items").EnumerateArray().ToArray();
    }
}

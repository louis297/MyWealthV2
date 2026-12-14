using System.Text.Json;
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
}

using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R11, R12, R30, R33: the two changes a Tenant names, raised by the check on
/// demand.</summary>
[Parallelizable]
public class ReviewCheckChangesTests : TestBase
{
    /// <summary>A record of Ned (family name Leeworthy) approved over HTTP, so that the approval keeps its
    /// indicators.</summary>
    private static async Task<NominatedWorld> ApprovedWorldAsync() => (await DecisionHttp.ApprovedWorldAsync()).World;

    private static async Task<Guid> AddAccountAsync(
        NominatedWorld world, string accountName, string accountNumber = "06-0123-0456789-00")
    {
        var response = await NominatedBankAccountHttp.PostAsync(world.AdviserToken.AccessToken,
            NominatedBankAccountHttp.Body(world.Customer.PublicId, accountNumber: accountNumber, accountName: accountName));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Created, content);
        using var json = System.Text.Json.JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    [Test]
    public async Task ATaxResidencyChangedToOverseas_RaisesAReason_FromNewZealandToOverseas_Once()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await TaxProfileHttp.SetAsync(world.AdviserToken.AccessToken, customer, "Overseas", true, null);

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);

        var stored = (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem();
        stored.Kind.ShouldBe(ReviewReasonKind.TaxResidencyChanged);
        stored.FactKey.ShouldBe("1:Overseas");
        var item = (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldHaveSingleItem();
        item.GetProperty("detail").GetProperty("from").GetString().ShouldBe("NewZealand");
        item.GetProperty("detail").GetProperty("to").GetString().ShouldBe("Overseas");
    }

    [Test]
    public async Task ATaxResidencyChangedBackToNewZealand_RaisesAReason_FromOverseas()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.Customer.PublicId;
        await TaxProfileHttp.SetAsync(world.AdviserToken.AccessToken, customer, "Overseas", true, null);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);
        (await ReviewHttp.StoredAsync(customer)).ShouldBeEmpty();

        await TaxProfileHttp.SetAsync(world.AdviserToken.AccessToken, customer, "NewZealand", true, 17.5m);
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);

        var stored = (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem();
        (stored.ResidencyFrom, stored.ResidencyTo).ShouldBe((TaxResidency.Overseas, TaxResidency.NewZealand));
    }

    [Test]
    public async Task AnUnchangedTaxResidency_RaisesNothing()
    {
        var world = await ApprovedWorldAsync();
        await TaxProfileHttp.SetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "NewZealand", true, 17.5m);

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnApprovalThatKeptNoIndicators_RaisesNoTaxResidencyReason()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "Overseas", true, null);

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ATaxResidencyChange_TakenOffTheTenantsChanges_RaisesNothing_AndClosesNothing()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await TaxProfileHttp.SetAsync(world.AdviserToken.AccessToken, customer, "Overseas", true, null);
        await ReviewDb.SetReviewAsync(world.Tenant.Id, ReviewSettings.Create([ReviewReasonKind.BankAccountName], 12));

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);
        (await ReviewHttp.StoredAsync(customer)).ShouldBeEmpty();

        await ReviewDb.SetReviewAsync(world.Tenant.Id, ReviewSettings.Starting);
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);
        await ReviewDb.SetReviewAsync(world.Tenant.Id, ReviewSettings.Create([], 12));
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);

        (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem().Status.ShouldBe(ReviewReasonStatus.Open);
    }

    [Test]
    public async Task APendingAccountInAnotherName_RaisesAReason_KeyedByTheAccount_Once()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var account = await AddAccountAsync(world, "J Smith");

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);
        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, customer);

        (await ReviewHttp.StoredAsync(customer)).ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.BankAccountName);
        var item = (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, customer)).ShouldHaveSingleItem();
        item.GetProperty("detail").GetProperty("nominatedBankAccount").GetGuid().ShouldBe(account);
    }

    [Test]
    public async Task AVerifiedAccountInAnotherName_RaisesAReason_AndEachAccountItsOwn()
    {
        var world = await ApprovedWorldAsync();
        var first = await AddAccountAsync(world, "Fleet Holdings Ltd");
        await NominatedBankAccountHttp.VerifyAsync(world.TenantAdmin.AccessToken, first);
        await AddAccountAsync(world, "A N Other", "06-0123-0456790-00");

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).Select(reason => reason.Kind)
            .ShouldBe([ReviewReasonKind.BankAccountName, ReviewReasonKind.BankAccountName]);
    }

    [Test]
    public async Task ATrustsAccount_InTheTrustsName_OrInATrusteesName_RaisesNothing_AndOneInNeitherRaisesAReason()
    {
        var (world, _, _) = await EntityHttp.VerifiedTrustAsync();
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ShouldBeNoContent(await DecisionHttp.PostAsync(
            world.TenantAdmin.AccessToken, world.Customer.PublicId, "approve", EnhancedHttp.ApproveBody(rating: "Medium")));
        await AddAccountAsync(world, "Harper Family Trust");
        await AddAccountAsync(world, "R and J Harper", "06-0123-0456790-00");
        var neither = await AddAccountAsync(world, "Example Holdings Ltd", "06-0123-0456791-00");

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldHaveSingleItem().Kind.ShouldBe(ReviewReasonKind.BankAccountName);
        (await ReviewHttp.ReasonsAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).ShouldHaveSingleItem()
            .GetProperty("detail").GetProperty("nominatedBankAccount").GetGuid().ShouldBe(neither);
    }

    [TestCase("Jordan Leeworthy")]
    [TestCase("MR J & MRS M LEE-WORTHY")]
    public async Task AnAccountThatHoldsTheFamilyName_RaisesNothing(string accountName)
    {
        var world = await ApprovedWorldAsync();
        await AddAccountAsync(world, accountName);

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [TestCase("reject")]
    [TestCase("remove")]
    public async Task ARejectedOrRemovedAccount_RaisesNothing(string action)
    {
        var world = await ApprovedWorldAsync();
        var account = await AddAccountAsync(world, "J Smith");
        var response = await NominatedBankAccountHttp.ActAsync(world.TenantAdmin.AccessToken, account, action, "Not the customer's.");
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task AnAccountInAnotherName_TakenOffTheTenantsChanges_RaisesNothing()
    {
        var world = await ApprovedWorldAsync();
        await AddAccountAsync(world, "J Smith");
        await ReviewDb.SetReviewAsync(world.Tenant.Id, ReviewSettings.Create([ReviewReasonKind.TaxResidencyChanged], 12));

        await ReviewHttp.CheckAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await ReviewHttp.StoredAsync(world.Customer.PublicId)).ShouldBeEmpty();
    }
}

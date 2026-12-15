using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-identity-checks R29, R31: a link by first payment completed by naming the deposit, what it
/// copies, and the receipts it refuses.</summary>
[Parallelizable]
public class FirstPaymentLinkTests : TestBase
{
    private static readonly IdentityCheckFinding Matched = new(
        "Sample passport register", IdentityCheckOutcome.Matched, IdentityCheckOutcome.Matched, IdentityCheckOutcome.NotChecked, null);

    private static readonly string Today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    /// <summary>§1.1 step 4: an electronic verification that rests on <paramref name="check"/>, with a link by
    /// <paramref name="mechanism"/> that is open.</summary>
    private static Dictionary<string, object?> Linked(Guid check, string mechanism) => new()
    {
        ["verifies"] = new[] { "Name", "DateOfBirth" },
        ["method"] = "Electronic",
        ["documents"] = Array.Empty<Guid>(),
        ["identityChecks"] = new[] { check },
        ["link"] = new Dictionary<string, object?>
        {
            ["mechanism"] = mechanism,
            ["note"] = "The first deposit must come from a bank account in the Customer's own name.",
            ["completedOn"] = null
        },
        ["verifiedOn"] = "2026-12-16"
    };

    /// <summary>The world of deposit matching, whose approved Customer is verified by an electronic verification with an
    /// open link by <paramref name="mechanism"/>.</summary>
    private static async Task<(DepositMatchingWorld World, Guid Verification)> LinkWorldAsync(
        string mechanism = "FirstPayment", string name = "North Advisory", string code = "north-advisory")
    {
        var world = await DepositMatchingWorld.CreateAsync(name, code);
        var token = world.TenantAdmin.AccessToken;
        var party = EvidenceHttp.PartyIdOf(await EvidenceHttp.GetEvidenceAsync(token, world.Customer.PublicId));
        var check = await DueDiligenceFixture.AnswerIdentityCheckAsync(world.Customer.PublicId, party, Matched);
        var verification = await EvidenceHttp.AddVerificationAsync(token, world.Customer.PublicId, party, Linked(check, mechanism));
        return (world, verification);
    }

    /// <summary>A receipt from <c>NGATA C</c> with the account's deposit reference, matched and posted as a deposit:
    /// the line and the deposit with its bank receipt detail.</summary>
    private static async Task<(BankStatementLine Line, Transaction Deposit)> DepositAsync(DepositMatchingWorld world)
    {
        var sent = BankFeedHttp.Feed.AddReceipt(
            world.ClientMoney.AccountNumber, 500m, world.ClientMoney.Currency, world.DepositReference,
            payerName: "NGATA C", payerAccount: "12-3456-7897788-00");
        await BankFeedHttp.RunAsync();
        var line = await BankFeedHttp.LineAsync(sent.Id!);
        return (line, await TransactionAsync(line.MatchedTransactionId!.Value));
    }

    private static async Task<Transaction> TransactionAsync(int id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().AsNoTracking().Include(row => row.BankReceiptDetail)
            .SingleAsync(row => row.Id == id);
    }

    private static string CompletePath(Guid customerId, Guid verificationId) =>
        $"{DueDiligenceHttp.Path(customerId)}/verifications/{verificationId}/link/complete";

    private static Task<HttpResponseMessage> CompleteAsync(DepositMatchingWorld world, Guid verification, Guid? receipt, string? note = null) =>
        DueDiligenceHttp.Send(HttpMethod.Post, CompletePath(world.Customer.PublicId, verification), world.TenantAdmin.AccessToken,
            new Dictionary<string, object?> { ["completedOn"] = Today, ["note"] = note, ["receipt"] = receipt });

    private static async Task<JsonElement> LinkAsync(DepositMatchingWorld world, Guid verification) =>
        EvidenceHttp.Verifications(await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId))
            .Single(item => item.GetProperty("id").GetGuid() == verification)
            .GetProperty("link");

    [Test]
    public async Task ACompletionWithTheDeposit_CopiesItsValueDatePayerNameAndMaskedAccount_AndALaterReversalLeavesTheCopy()
    {
        var (world, verification) = await LinkWorldAsync();
        var (line, deposit) = await DepositAsync(world);
        var detail = deposit.BankReceiptDetail.ShouldNotBeNull();

        await DecisionHttp.ShouldBeNoContent(await CompleteAsync(world, verification, deposit.PublicId));

        var receipt = (await LinkAsync(world, verification)).GetProperty("completed").GetProperty("receipt");
        receipt.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["transaction", "valueDate", "payerName", "payerAccount"], ignoreOrder: true);
        receipt.GetProperty("transaction").GetGuid().ShouldBe(deposit.PublicId);
        receipt.GetProperty("valueDate").GetString().ShouldBe(detail.ValueDate.ToString("yyyy-MM-dd"));
        receipt.GetProperty("payerName").GetString().ShouldBe("NGATA C");
        receipt.GetProperty("payerAccount").GetString().ShouldBe(detail.PayerAccount);
        receipt.GetProperty("payerAccount").GetString()!.ShouldEndWith("7788");
        IdentityCheckHttp.Party(await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId),
                EvidenceHttp.PartyIdOf(await EvidenceHttp.GetEvidenceAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)))
            .GetProperty("linkOpen").GetBoolean().ShouldBeFalse();

        var unmatch = await StatementLineHttp.ActAsync(
            world.TenantAdmin.AccessToken, line.PublicId, "unmatch", new() { ["note"] = "Paid into the wrong account." });
        unmatch.StatusCode.ShouldBe(HttpStatusCode.NoContent, await unmatch.Content.ReadAsStringAsync());

        var kept = (await LinkAsync(world, verification)).GetProperty("completed").GetProperty("receipt");
        kept.GetProperty("transaction").GetGuid().ShouldBe(deposit.PublicId);
        kept.GetProperty("payerName").GetString().ShouldBe("NGATA C");
    }

    [Test]
    public async Task AReversedDeposit_AndTheReversal_AreRefusedAtReceipt()
    {
        var (world, verification) = await LinkWorldAsync();
        var (line, deposit) = await DepositAsync(world);
        var unmatch = await StatementLineHttp.ActAsync(
            world.TenantAdmin.AccessToken, line.PublicId, "unmatch", new() { ["note"] = "Paid into the wrong account." });
        unmatch.StatusCode.ShouldBe(HttpStatusCode.NoContent, await unmatch.Content.ReadAsStringAsync());
        var reversal = await TransactionAsync((await TransactionAsync(deposit.Id)).ReversedByTransactionId!.Value);
        reversal.Type.ShouldBe(TransactionType.Reversal);

        foreach (var receipt in new[] { deposit.PublicId, reversal.PublicId })
        {
            (await DecisionHttp.ErrorsAtAsync(await CompleteAsync(world, verification, receipt), "Receipt"))
                .ShouldBe([VerificationLink.ReceiptMessage]);
        }

        (await LinkAsync(world, verification)).GetProperty("open").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task ADepositOfAnotherTenant_ATransactionWithNoBankReceiptDetail_AndAnUnknownId_AreRefusedAtReceipt()
    {
        var (world, verification) = await LinkWorldAsync();
        var south = await DepositMatchingWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, southDeposit) = await DepositAsync(south);
        Guid seeded;
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == world.AccountId);
            var transaction = Transaction.Post(
                world.Tenant.Id, account.Id, TransactionType.TransferIn, 100m, account.Currency, DateTimeOffset.UtcNow,
                "Seeded deposit", null, TransactionSource.Seed, 0m, 0);
            transaction.CreatedBy = "test";
            transaction.CashLegs.ForEach(leg => leg.CreatedBy = "test");
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync();
            seeded = transaction.PublicId;
        }

        foreach (var receipt in new[] { southDeposit.PublicId, seeded, Guid.NewGuid() })
        {
            (await DecisionHttp.ErrorsAtAsync(await CompleteAsync(world, verification, receipt), "Receipt"))
                .ShouldBe([VerificationLink.ReceiptMessage]);
        }
    }

    [Test]
    public async Task AReceipt_OnALinkOfAnotherMechanism_IsRefusedAtReceipt()
    {
        var (world, verification) = await LinkWorldAsync("InPersonVisit");
        var (_, deposit) = await DepositAsync(world);

        (await DecisionHttp.ErrorsAtAsync(await CompleteAsync(world, verification, deposit.PublicId), "Receipt"))
            .ShouldBe([VerificationLink.ReceiptMechanismMessage]);
    }

    [Test]
    public async Task AFirstPayment_CompletedWithNoReceipt_NeedsANote_AndThenReadsNoReceipt()
    {
        var (world, verification) = await LinkWorldAsync();

        (await DecisionHttp.ErrorsAtAsync(await CompleteAsync(world, verification, null), "Note"))
            .ShouldBe([VerificationLink.FirstPaymentNoteMessage]);
        await DecisionHttp.ShouldBeNoContent(
            await CompleteAsync(world, verification, null, "The Customer's bank statement shows the payment from their account."));

        var completed = (await LinkAsync(world, verification)).GetProperty("completed");
        completed.GetProperty("receipt").ValueKind.ShouldBe(JsonValueKind.Null);
        completed.GetProperty("note").GetString().ShouldStartWith("The Customer's bank statement");
    }
}

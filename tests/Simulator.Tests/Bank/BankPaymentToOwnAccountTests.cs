using System.Net;
using System.Text.Json;
using MyWealthV2.Simulator.Tests.Control;
using MyWealthV2.Simulator.Tests.Hosting;

namespace MyWealthV2.Simulator.Tests.Bank;

/// <summary>Fund dealing R31 (docs/features/fund-dealing.md): a payment between two bank accounts of the simulator arrives on
/// the second one.</summary>
public class BankPaymentToOwnAccountTests
{
    private const string Payer = "SIM-DEMO-USD";
    private const string Payee = "SIM-FUND-USD";

    private SimulatorFactory _factory = null!;
    private HttpClient _control = null!;
    private HttpClient _party = null!;

    [OneTimeSetUp]
    public void StartHost()
    {
        _factory = new SimulatorFactory();
        _control = _factory.SessionClient();
        _party = _factory.PartyClient();
    }

    [OneTimeTearDown]
    public void StopHost()
    {
        _party.Dispose();
        _control.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task ResetState()
    {
        _factory.Clock.Set(TestClock.Start);
        await Sql.ExecuteAsync(SimulatorTestSetup.ConnectionString, BankHttp.ResetBank);
        (await BankHttp.OpenAsync(_control, Payer, name: "Client money")).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await BankHttp.OpenAsync(_control, Payee, name: "Balanced Fund")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static Dictionary<string, object?> Payment(string payee = Payee)
    {
        var body = BankHttp.Payment(amount: 1_250.55m);
        body["reference"] = "DS-8A41C09D2E7B";
        body["payee"] = new Dictionary<string, object?> { ["accountNumber"] = payee, ["name"] = "Balanced Fund" };
        return body;
    }

    private async Task<string> PayOkAsync(Dictionary<string, object?> body)
    {
        var response = await BankHttp.PayAsync(_party, Payer, body);
        var content = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.ShouldBeTrue(content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("paymentId").GetString()!;
    }

    private async Task<decimal> BalanceAsync(string accountNumber) =>
        (await BankHttp.AccountsAsync(_control)).GetProperty("items").EnumerateArray()
        .Single(item => item.GetProperty("accountNumber").GetString() == accountNumber).GetProperty("balance").GetDecimal();

    [Test]
    public async Task ItAddsACreditLine_WithTheReference_AndThePayingAccount()
    {
        await PayOkAsync(Payment());

        var debit = (await BankHttp.FeedOkAsync(_party, Payer)).Items.ShouldHaveSingleItem();
        var credit = (await BankHttp.FeedOkAsync(_party, Payee)).Items.ShouldHaveSingleItem();
        (Text(credit, "direction"), credit.GetProperty("amount").GetDecimal(), Text(credit, "currency"), Text(credit, "reference"),
                Text(credit, "payerName"), Text(credit, "payerAccount"), Text(credit, "returnOf"), Text(credit, "kind"))
            .ShouldBe(("Credit", 1_250.55m, "USD", "DS-8A41C09D2E7B", "Client money", Payer, null, null));
        Text(credit, "valueDate").ShouldBe(Text(debit, "valueDate"));
        Text(credit, "id").ShouldNotBe(Text(debit, "id"));
        (await BalanceAsync(Payer)).ShouldBe(-1_250.55m);
        (await BalanceAsync(Payee)).ShouldBe(1_250.55m);
    }

    /// <summary>The same instruction again is answered as before, and nothing arrives twice.</summary>
    [Test]
    public async Task TheSameInstructionAgain_AddsNothing()
    {
        var body = Payment();
        var first = await PayOkAsync(body);

        (await PayOkAsync(body)).ShouldBe(first);

        (await BankHttp.FeedOkAsync(_party, Payee)).Items.ShouldHaveSingleItem();
    }

    [Test]
    public async Task AHeldPayment_ArrivesWhenItIsExecuted()
    {
        (await BankHttp.SetModeAsync(_control, "Hold")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var paymentId = await PayOkAsync(Payment());
        (await BankHttp.FeedOkAsync(_party, Payee)).Items.ShouldBeEmpty();

        (await _control.PostJsonAsync($"/control/bank/payments/{paymentId}/execute", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await BankHttp.FeedOkAsync(_party, Payer)).Items.ShouldHaveSingleItem();
        var credit = (await BankHttp.FeedOkAsync(_party, Payee)).Items.ShouldHaveSingleItem();
        (credit.GetProperty("amount").GetDecimal(), Text(credit, "reference")).ShouldBe((1_250.55m, "DS-8A41C09D2E7B"));
    }

    [Test]
    public async Task ItsReturn_TakesTheMoneyFromThePayeeAgain()
    {
        var paymentId = await PayOkAsync(Payment());
        var credit = (await BankHttp.FeedOkAsync(_party, Payee)).Items.ShouldHaveSingleItem();

        (await _control.PostJsonAsync($"/control/bank/payments/{paymentId}/return", """{ "reason": "Account blocked" }"""))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var back = (await BankHttp.FeedOkAsync(_party, Payer)).Items[^1];
        (Text(back, "direction"), Text(back, "returnReason")).ShouldBe(("Credit", "Account blocked"));
        var taken = (await BankHttp.FeedOkAsync(_party, Payee)).Items;
        taken.Count.ShouldBe(2);
        (Text(taken[1], "direction"), taken[1].GetProperty("amount").GetDecimal(), Text(taken[1], "returnOf"), Text(taken[1], "returnReason"))
            .ShouldBe(("Debit", 1_250.55m, Text(credit, "id"), "Account blocked"));
        (await BalanceAsync(Payer)).ShouldBe(0m);
        (await BalanceAsync(Payee)).ShouldBe(0m);
    }

    /// <summary>A payee outside the simulator, and an account of it in another currency, are as they were: one debit line.</summary>
    [Test]
    public async Task APayeeThatIsNotAnAccountInTheCurrency_GetsNoLine()
    {
        const string dollars = "SIM-FUND-NZD";
        await BankHttp.OpenOkAsync(_control, dollars, "NZD");

        await PayOkAsync(Payment(dollars));
        var outside = await PayOkAsync(Payment("06-0123-0456789-00"));
        (await _control.PostJsonAsync($"/control/bank/payments/{outside}/return", """{ "reason": "Closed" }""")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await BankHttp.FeedOkAsync(_party, Payer)).Items.Count.ShouldBe(3);
        (await BankHttp.FeedOkAsync(_party, Payee)).Items.ShouldBeEmpty();
        (await BankHttp.FeedOkAsync(_party, dollars)).Items.ShouldBeEmpty();
    }

    private static string? Text(JsonElement item, string field) =>
        item.TryGetProperty(field, out var value) && value.ValueKind != JsonValueKind.Null ? value.GetString() : null;
}

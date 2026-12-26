using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund charges R1, R7 to R11 and R37 (docs/features/fund-charges.md): the expenses of a fund, by their
/// routes.</summary>
[Parallelizable]
public class FundExpenseRouteTests : TestBase
{
    private static DateOnly Today => FundChargeHttp.Today;

    private static (HttpMethod Method, string Path, object? Body)[] Routes(Guid fundId, Guid expenseId)
    {
        var (list, item) = (FundChargeHttp.ExpensesPath(fundId), FundChargeHttp.ExpensesPath(fundId, expenseId));
        var rowVersion = FundChargeHttp.AnyRowVersion;
        return
        [
            (HttpMethod.Get, list, null),
            (HttpMethod.Get, item, null),
            (HttpMethod.Post, list, FundChargeHttp.ExpenseBody(Today.AddDays(30))),
            (HttpMethod.Put, item, FundChargeHttp.ExpenseBody(Today.AddDays(30), new { rowVersion })),
            (HttpMethod.Delete, item, null),
            (HttpMethod.Post, $"{item}/approve", new { rowVersion }),
            (HttpMethod.Post, $"{item}/stop", new { lastDay = Today.AddDays(40), reason = "It ends.", rowVersion })
        ];
    }

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect_OnEveryRoute()
    {
        foreach (var (method, path, body) in Routes(Guid.NewGuid(), Guid.NewGuid()))
        {
            var response = await TenantHttp.Send(method, path, accessToken: null, body);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, $"{method} {path}");
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task ATenantAdminWrites_TheOfficerAndTheSystemAdminRead_AndNobodyElseDoes()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(1));

        foreach (var (method, path, body) in Routes(world.FundId, id))
        {
            foreach (var token in new[] { world.Adviser, world.Customer })
            {
                (await TenantHttp.Send(method, path, token, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"{method} {path}");
            }

            foreach (var token in new[] { world.Officer, world.System })
            {
                (await TenantHttp.Send(method, path, token, body)).StatusCode.ShouldBe(
                    method == HttpMethod.Get ? HttpStatusCode.OK : HttpStatusCode.Forbidden, $"{method} {path}");
            }
        }
    }

    [Test]
    public async Task AFundOfAnotherTenant_Returns404_OnEveryRoute()
    {
        var world = await FundWorld.CreateAsync();
        var other = await FundWorld.ForAsync("South Advisory", "south-advisory");
        var id = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(1));

        foreach (var (method, path, body) in Routes(world.FundId, id))
        {
            (await TenantHttp.Send(method, path, other.Admin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {path}");
        }

        FundHttp.Text(await ItemAsync(world, id), "status").ShouldBe("Proposed");
    }

    /// <summary>The expense of §1.1: 7,320.00 over 366 days is 20.00000000 a day. The person who entered it does not approve
    /// it.</summary>
    [Test]
    public async Task AnExpense_IsEnteredByOnePerson_AndApprovedByASecond()
    {
        var world = await FundWorld.CreateAsync();
        var from = Today.AddDays(7);
        var response = await TenantHttp.Send(
            HttpMethod.Post, FundChargeHttp.ExpensesPath(world.FundId), world.Admin,
            FundChargeHttp.ExpenseBody(from, new { name = "  Supervisor fee, year to February 2028 " }));

        var id = await FundChargeHttp.CreatedAsync(response);
        response.Headers.Location!.ToString().ShouldBe(FundChargeHttp.ExpensesPath(world.FundId, id));
        var proposed = await ItemAsync(world, id);
        proposed.EnumerateObject().Select(field => field.Name).ShouldBe(
        [
            "id", "name", "currency", "amount", "from", "to", "lastDay", "days", "dailyAmount", "status", "accruedAmount", "paidAmount",
            "payableAmount", "enteredBy", "enteredAt", "approvedBy", "approvedAt", "stopped", "memo", "rowVersion"
        ]);
        (FundHttp.Text(proposed, "name"), FundHttp.Text(proposed, "currency"), proposed.GetProperty("amount").GetDecimal())
            .ShouldBe(("Supervisor fee, year to February 2028", "NZD", 7320.00m));
        (FundHttp.Text(proposed, "from"), FundHttp.Text(proposed, "to"), FundHttp.Text(proposed, "lastDay"), proposed.GetProperty("days").GetInt32())
            .ShouldBe((Text(from), Text(from.AddDays(365)), Text(from.AddDays(365)), 366));
        (proposed.GetProperty("dailyAmount").GetDecimal(), FundHttp.Text(proposed, "status"), FundHttp.Text(proposed, "memo"))
            .ShouldBe((20m, "Proposed", "Supervisor's fee letter of 12 February 2027"));
        new[] { "accruedAmount", "paidAmount", "payableAmount" }.Select(field => proposed.GetProperty(field).GetDecimal()).ShouldBe([0m, 0m, 0m]);
        var entered = proposed.GetProperty("enteredBy").GetProperty("id").GetGuid();
        (proposed.GetProperty("approvedBy").ValueKind, proposed.GetProperty("stopped").ValueKind).ShouldBe((JsonValueKind.Null, JsonValueKind.Null));

        await FundHttp.ShouldRefuseAsync(
            await FundChargeHttp.MoveAsync(world.Admin, world.FundId, id, "approve"), "", "A fund expense is approved by a second person.");
        (await FundChargeHttp.MoveAsync(world.SecondAdmin, world.FundId, id, "approve")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var approved = await ItemAsync(world, id);
        FundHttp.Text(approved, "status").ShouldBe("Approved");
        approved.GetProperty("approvedBy").GetProperty("id").GetGuid().ShouldNotBe(entered);
        approved.GetProperty("approvedBy").GetProperty("name").GetString().ShouldBe("Tia Admin");
        approved.GetProperty("approvedAt").GetDateTimeOffset().ShouldBeGreaterThanOrEqualTo(approved.GetProperty("enteredAt").GetDateTimeOffset());
        await FundHttp.ShouldRefuseAsync(
            await FundChargeHttp.MoveAsync(world.Admin, world.FundId, id, "approve"), "", "This expense is already approved.");
    }

    /// <summary>R8, R9: the person who changes an expense is the one who entered it from then on.</summary>
    [Test]
    public async Task AProposedExpense_IsReplacedAsAWhole_AndDeleted()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(1));
        var path = FundChargeHttp.ExpensesPath(world.FundId, id);
        var rowVersion = await FundChargeHttp.RowVersionAsync(world.Admin, path);
        var body = FundChargeHttp.ExpenseBody(Today.AddDays(2), new { name = "Audit fee", amount = 100.01m, to = Today.AddDays(4), memo = (string?)null, rowVersion });

        var response = await TenantHttp.Send(HttpMethod.Put, path, world.SecondAdmin, body);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        var changed = await ItemAsync(world, id);
        (FundHttp.Text(changed, "name"), changed.GetProperty("amount").GetDecimal(), changed.GetProperty("days").GetInt32(),
                changed.GetProperty("dailyAmount").GetDecimal(), FundHttp.Text(changed, "memo"))
            .ShouldBe(("Audit fee", 100.01m, 3, 33.33666667m, null));
        FundHttp.Text(changed, "lastDay").ShouldBe(Text(Today.AddDays(4)));
        changed.GetProperty("enteredBy").GetProperty("name").GetString().ShouldBe("Tia Admin");
        var stale = await TenantHttp.Send(HttpMethod.Put, path, world.Admin, body);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemResponse.ReadAsync(stale)).Code.ShouldBe("stale_row_version");
        await FundHttp.ShouldRefuseAsync(
            await FundChargeHttp.MoveAsync(world.SecondAdmin, world.FundId, id, "approve"), "", "A fund expense is approved by a second person.");

        (await TenantHttp.Send(HttpMethod.Delete, path, world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantHttp.Send(HttpMethod.Get, path, world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AnApprovedExpense_IsNotChangedAndNotDeleted()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FundChargeHttp.ApprovedExpenseAsync(world, Today.AddDays(1));
        var path = FundChargeHttp.ExpensesPath(world.FundId, id);
        const string message = "This expense is approved and cannot be changed. Stop it and enter another.";

        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(
                HttpMethod.Put, path, world.Admin,
                FundChargeHttp.ExpenseBody(Today.AddDays(2), new { rowVersion = await FundChargeHttp.RowVersionAsync(world.Admin, path) })),
            "", message);
        await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Delete, path, world.Admin), "", message);
        FundHttp.Text(await ItemAsync(world, id), "from").ShouldBe(Text(Today.AddDays(1)));
    }

    [Test]
    public async Task AnExpense_WhoseFirstDayHasCome_IsNotApproved()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(1));
        await MoveDaysAsync(id, Today);

        await FundHttp.ShouldRefuseAsync(
            await FundChargeHttp.MoveAsync(world.SecondAdmin, world.FundId, id, "approve"), "From",
            "The first day of this expense has come. Change its days first.");
        FundHttp.Text(await ItemAsync(world, id), "status").ShouldBe("Proposed");
    }

    [Test]
    public async Task AStop_BringsTheLastDayForward_AndKeepsTheDailyAmount()
    {
        var world = await FundWorld.CreateAsync();
        var from = Today.AddDays(7);
        var id = await FundChargeHttp.ApprovedExpenseAsync(world, from);
        const string reason = "The supervisor changes on 1 October.";

        (await FundChargeHttp.MoveAsync(world.Admin, world.FundId, id, "stop", new { lastDay = from.AddDays(30), reason = $" {reason} " }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var stopped = await ItemAsync(world, id);
        (FundHttp.Text(stopped, "status"), FundHttp.Text(stopped, "to"), FundHttp.Text(stopped, "lastDay"), stopped.GetProperty("dailyAmount").GetDecimal())
            .ShouldBe(("Approved", Text(from.AddDays(365)), Text(from.AddDays(30)), 20m));
        var stop = stopped.GetProperty("stopped");
        stop.EnumerateObject().Select(field => field.Name).ShouldBe(["lastDay", "reason", "by", "at"]);
        (FundHttp.Text(stop, "lastDay"), FundHttp.Text(stop, "reason")).ShouldBe((Text(from.AddDays(30)), reason));
        stop.GetProperty("by").GetProperty("id").GetGuid().ShouldBe(stopped.GetProperty("enteredBy").GetProperty("id").GetGuid());

        // A day before its first one: it never accrues (R10).
        (await FundChargeHttp.MoveAsync(world.Admin, world.FundId, id, "stop", new { lastDay = Today, reason })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        FundHttp.Text(await ItemAsync(world, id), "lastDay").ShouldBe(Text(Today));
    }

    [Test]
    public async Task AStop_NeedsAnApprovedExpense_AndADayThatHasNotPassed_BeforeTheLast()
    {
        var world = await FundWorld.CreateAsync();
        var from = Today.AddDays(7);
        var proposed = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, from);
        var id = await FundChargeHttp.ApprovedExpenseAsync(world, from);
        const string reason = "It ends.";
        const string message = "LastDay must be on or after today (UTC) and before the last day of the expense.";

        await FundHttp.ShouldRefuseAsync(
            await FundChargeHttp.MoveAsync(world.Admin, world.FundId, proposed, "stop", new { lastDay = from, reason }), "",
            "Only an approved expense can be stopped.");
        foreach (var lastDay in new[] { Today.AddDays(-1), from.AddDays(365), from.AddDays(400) })
        {
            await FundHttp.ShouldRefuseAsync(
                await FundChargeHttp.MoveAsync(world.Admin, world.FundId, id, "stop", new { lastDay, reason }), "LastDay", message);
        }

        foreach (var text in new[] { null, "  ", new string('x', 501) })
        {
            await FundHttp.ShouldRefuseAsync(
                await FundChargeHttp.MoveAsync(world.Admin, world.FundId, id, "stop", new { lastDay = from, reason = text }), "Reason",
                "Reason must be 1 to 500 characters.");
        }

        (await ItemAsync(world, id)).GetProperty("stopped").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ABody_KeepsTheShapeOfEachField()
    {
        var world = await FundWorld.CreateAsync();
        var from = Today.AddDays(1);
        const string amount = "Amount must be above 0 and at most 9,999,999,999.9999, with at most 2 decimal places.";
        const string to = "To must be on or after From, and at most 366 days in all.";

        foreach (var (with, field, message) in new (object, string, string)[]
                 {
                     (new { name = " " }, "Name", "Name must be 1 to 200 characters."),
                     (new { name = new string('x', 201) }, "Name", "Name must be 1 to 200 characters."),
                     (new { memo = new string('x', 501) }, "Memo", "Memo must be 1 to 500 characters."),
                     (new { amount = 0m }, "Amount", amount),
                     (new { amount = 1.001m }, "Amount", amount),
                     (new { from = Today }, "From", "From must be after today (UTC)."),
                     (new { to = Today }, "To", to),
                     (new { to = from.AddDays(366) }, "To", to)
                 })
        {
            await FundHttp.ShouldRefuseAsync(
                await TenantHttp.Send(HttpMethod.Post, FundChargeHttp.ExpensesPath(world.FundId), world.Admin, FundChargeHttp.ExpenseBody(from, with)),
                field, message);
        }

        var empty = await FundHttp.JsonAsync(
            await TenantHttp.Send(HttpMethod.Post, FundChargeHttp.ExpensesPath(world.FundId), world.Admin, new { }), HttpStatusCode.BadRequest);
        empty.GetProperty("errors").EnumerateObject().Select(field => field.Name).ShouldBe(["Name", "Amount", "From", "To"], ignoreOrder: true);
        (await FundChargeHttp.ItemsAsync(world.Admin, FundChargeHttp.ExpensesPath(world.FundId))).ShouldBeEmpty();
    }

    [Test]
    public async Task TheList_HasTheLatestFirstDayFirst_AndIsFilteredByStatus()
    {
        var world = await FundWorld.CreateAsync();
        var near = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(1));
        var far = await FundChargeHttp.ApprovedExpenseAsync(world, Today.AddDays(30));
        var middle = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(10));
        var path = FundChargeHttp.ExpensesPath(world.FundId);

        (await IdsAsync("")).ShouldBe([far, middle, near]);
        (await IdsAsync("?status=proposed")).ShouldBe([middle, near]);
        (await IdsAsync("?status=Approved")).ShouldBe([far]);
        (await IdsAsync("?status=Approved,Proposed&page=2&pageSize=2")).ShouldBe([near]);
        await FundHttp.ShouldRefuseAsync(
            await TenantHttp.Send(HttpMethod.Get, $"{path}?status=Stopped", world.Admin), "Status",
            "Status must be one or more of Proposed, Approved, comma-separated.");

        async Task<List<Guid>> IdsAsync(string query) =>
            (await FundChargeHttp.ItemsAsync(world.Admin, path + query)).Select(row => row.GetProperty("id").GetGuid()).ToList();
    }

    [Test]
    public async Task AClosedFund_TakesNoWrite_AndIsStillRead()
    {
        var world = await FundWorld.CreateAsync();
        var id = await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(30));
        (await FundHttp.SetOpenAsync(world.Admin, world.FundId, open: false)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var (method, path, body) in Routes(world.FundId, id).Where(route => route.Method != HttpMethod.Get))
        {
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(method, path, world.SecondAdmin, body), "", "The fund is closed.");
        }

        FundHttp.Text(await ItemAsync(world, id), "status").ShouldBe("Proposed");
    }

    [Test]
    public async Task AnExpenseOfAnotherFund_AndAnUnknownExpense_Return404()
    {
        var world = await FundWorld.CreateAsync();
        var second = await FundHttp.OpenAsync(world.Admin, "North Growth Fund");
        var id = await FundChargeHttp.EnterExpenseAsync(world.Admin, second, Today.AddDays(10));

        foreach (var (fundId, expenseId) in new[] { (world.FundId, id), (second, Guid.NewGuid()) })
        {
            var list = FundChargeHttp.ExpensesPath(fundId);
            foreach (var (method, path, body) in Routes(fundId, expenseId).Where(route => route.Path != list))
            {
                (await TenantHttp.Send(method, path, world.SecondAdmin, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound, $"{method} {path}");
            }
        }
    }

    /// <summary>R1: a <c>tenantId</c> in a query or a body is refused, and a write needs its <c>rowVersion</c>.</summary>
    [Test]
    public async Task ACallerOfATenant_NamesNoTenant_AndAWriteNeedsItsRowVersion()
    {
        var world = await FundWorld.CreateAsync();
        var tenantId = world.Tenant.PublicId;
        const string message = "TenantId cannot be set.";
        var list = FundChargeHttp.ExpensesPath(world.FundId);
        var item = FundChargeHttp.ExpensesPath(world.FundId, await FundChargeHttp.EnterExpenseAsync(world.Admin, world.FundId, Today.AddDays(10)));
        var rowVersion = FundChargeHttp.AnyRowVersion;
        (HttpMethod Method, string Path, object Body)[] writes =
        [
            (HttpMethod.Post, list, FundChargeHttp.ExpenseBody(Today.AddDays(1), new { tenantId })),
            (HttpMethod.Put, item, FundChargeHttp.ExpenseBody(Today.AddDays(1), new { tenantId, rowVersion })),
            (HttpMethod.Post, $"{item}/approve", new { tenantId, rowVersion }),
            (HttpMethod.Post, $"{item}/stop", new { lastDay = Today.AddDays(20), reason = "It ends.", tenantId, rowVersion })
        ];

        foreach (var (method, path, body) in writes)
        {
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(method, path, world.Admin, body), "TenantId", message);
        }

        await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Delete, $"{item}?tenantId={tenantId}", world.Admin), "TenantId", message);
        foreach (var path in new[] { list, item })
        {
            await FundHttp.ShouldRefuseAsync(await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={tenantId}", world.Officer), "TenantId", message);
            (await TenantHttp.Send(HttpMethod.Get, $"{path}?tenantId={tenantId}", world.System)).StatusCode.ShouldBe(HttpStatusCode.OK, path);
        }

        foreach (var (method, path, body) in new (HttpMethod, string, object)[]
                 {
                     (HttpMethod.Put, item, FundChargeHttp.ExpenseBody(Today.AddDays(1))),
                     (HttpMethod.Post, $"{item}/approve", new { }),
                     (HttpMethod.Post, $"{item}/stop", new { lastDay = Today.AddDays(20), reason = "It ends." })
                 })
        {
            (await FundHttp.JsonAsync(await TenantHttp.Send(method, path, world.SecondAdmin, body), HttpStatusCode.BadRequest))
                .GetProperty("errors").EnumerateObject().Select(field => field.Name).ShouldBe(["RowVersion"], path);
        }
    }

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd");

    private static Task<JsonElement> ItemAsync(FundWorld world, Guid id) =>
        FundChargeHttp.GetAsync(world.Admin, FundChargeHttp.ExpensesPath(world.FundId, id));

    /// <summary>Moves the days of an expense so that its first one is <paramref name="from"/>, as time does.</summary>
    private static async Task MoveDaysAsync(Guid expenseId, DateOnly from)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE [FundExpenses]
             SET [FromDate] = {from}, [ToDate] = DATEADD(day, DATEDIFF(day, [FromDate], {from}), [ToDate]),
                 [LastDay] = DATEADD(day, DATEDIFF(day, [FromDate], {from}), [LastDay])
             WHERE [PublicId] = {expenseId}
             """);
    }
}

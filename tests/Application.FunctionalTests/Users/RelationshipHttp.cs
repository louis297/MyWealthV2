using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Users.Customers;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Users;

/// <summary>Due-diligence-file-and-register §8: the routes of an end of the business relationship.</summary>
internal static class RelationshipHttp
{
    public const string Note = "The customer asked to close. The last account was closed and paid out.";

    public static string Path(Guid customerId) => $"/users/customers/{customerId}/relationship-ends";

    public static string WithdrawPath(Guid customerId, Guid id) => $"{Path(customerId)}/{id}/withdraw";

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public static Task<HttpResponseMessage> StateAsync(
        string? token, Guid customerId, DateOnly? endedOn = null, string? note = Note) =>
        CustomerHttp.Send(HttpMethod.Post, Path(customerId), token, new Dictionary<string, object?>
        {
            ["endedOn"] = (endedOn ?? Today).ToString("yyyy-MM-dd"),
            ["note"] = note
        });

    public static Task<HttpResponseMessage> WithdrawAsync(string? token, Guid customerId, Guid id, string? note = "Wrong day.") =>
        CustomerHttp.Send(HttpMethod.Post, WithdrawPath(customerId, id), token, new Dictionary<string, object?> { ["note"] = note });

    public static async Task<JsonElement[]> ListAsync(string token, Guid customerId) =>
        (await EvidenceHttp.ReadAsync(await CustomerHttp.Send(HttpMethod.Get, Path(customerId), token)))
        .GetProperty("items").EnumerateArray().ToArray();

    /// <summary>The ends of a Customer as the database holds them.</summary>
    public static async Task<int> StoredCountAsync(int customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.BusinessRelationshipEnds.IgnoreQueryFilters().CountAsync(end => end.CustomerId == customerId);
    }
}

/// <summary>Due-diligence-file-and-register §9.1: gives a Customer an end of the relationship through the command, after
/// it has closed every account of the Customer in the database.</summary>
internal static class RelationshipFixture
{
    public static async Task<Guid> EndAsync(string tenantAdminToken, Guid customerPublicId, DateOnly? endedOn = null)
    {
        await CloseAccountsAsync(customerPublicId);
        return await EvidenceHttp.CreatedIdAsync(await RelationshipHttp.StateAsync(tenantAdminToken, customerPublicId, endedOn));
    }

    /// <summary>Sets every Account of the Customer to <c>Closed</c> straight in the database.</summary>
    public static async Task CloseAccountsAsync(Guid customerPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [Accounts] SET [Status] = {(int)AccountStatus.Closed}
            WHERE [CustomerId] = (SELECT [Id] FROM [Users] WHERE [PublicId] = {customerPublicId})
            """);
    }
}

using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Tenants;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The tax of a managed fund by its routes (docs/features/fund-tax.md §8).</summary>
internal static class FundTaxHttp
{
    public static string AttributionsPath(Guid fundId, string rest = "") => $"{FundHttp.Path}/{fundId}/attributions{rest}";

    public static List<JsonElement> Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToList();

    public static List<string> Fields(JsonElement item) => item.EnumerateObject().Select(field => field.Name).ToList();

    public static decimal? Number(JsonElement item, string field) =>
        item.GetProperty(field) is { ValueKind: JsonValueKind.Number } value ? value.GetDecimal() : null;
}

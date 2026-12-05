using System.Text.Json;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Reads <c>months</c> of a performance answer (performance-report R1–R3).</summary>
internal static class PerformanceMonths
{
    public static readonly string[] Fields =
    [
        "month", "from", "to", "dayCount", "through", "endValue", "moneyIn", "moneyOut", "advisoryFees", "approximate", "net", "gross"
    ];

    /// <summary>The field names of the first month, then those of its <c>net</c>.</summary>
    public static string[] Names(JsonElement item)
    {
        var months = item.GetProperty("months");
        months.GetArrayLength().ShouldBeGreaterThan(0);
        months[0].GetProperty("net").EnumerateObject().Select(property => property.Name).ShouldBe(["returnPercent", "toDatePercent"]);
        return months[0].EnumerateObject().Select(property => property.Name).ToArray();
    }

    public static List<(string?, string?, string?, int, string?, decimal?, decimal?, decimal?, decimal?, bool, decimal?, decimal?, decimal?, decimal?)>
        Of(JsonElement item) =>
        item.GetProperty("months").EnumerateArray().Select(month => (
                Text(month, "month"), Text(month, "from"), Text(month, "to"), month.GetProperty("dayCount").GetInt32(), Text(month, "through"),
                Decimal(month, "endValue"), Decimal(month, "moneyIn"), Decimal(month, "moneyOut"), Decimal(month, "advisoryFees"),
                month.GetProperty("approximate").GetBoolean(),
                Decimal(month.GetProperty("net"), "returnPercent"), Decimal(month.GetProperty("net"), "toDatePercent"),
                Decimal(month.GetProperty("gross"), "returnPercent"), Decimal(month.GetProperty("gross"), "toDatePercent")))
            .ToList();

    private static decimal? Decimal(JsonElement item, string name) =>
        item.GetProperty(name).ValueKind == JsonValueKind.Null ? null : item.GetProperty(name).GetDecimal();

    private static string? Text(JsonElement item, string name) => item.GetProperty(name).GetString();
}

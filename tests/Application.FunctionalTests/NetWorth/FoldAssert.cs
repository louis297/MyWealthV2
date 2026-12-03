using System.Text.Json;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary>Asserts on the JSON of an FX fold of the net-worth reads (valuation-history §8.1).</summary>
internal static class FoldAssert
{
    /// <summary>One line of a fold: <c>{ currency, total, status, fx, value }</c>.</summary>
    public static void Line(
        JsonElement line, string currency, decimal total, string status, (decimal Rate, DateOnly Date)? fx, decimal? value)
    {
        line.GetProperty("currency").GetString().ShouldBe(currency);
        line.GetProperty("total").GetDecimal().ShouldBe(total);
        Rated(line, status, fx, value);
    }

    /// <summary>The <c>status</c>, <c>fx</c> and <c>value</c> of a fold line or of a holding's fold.</summary>
    public static void Rated(JsonElement fold, string status, (decimal Rate, DateOnly Date)? fx, decimal? value)
    {
        fold.GetProperty("status").GetString().ShouldBe(status);
        if (fx is { } row)
        {
            fold.GetProperty("fx").GetProperty("rate").GetDecimal().ShouldBe(row.Rate);
            fold.GetProperty("fx").GetProperty("date").GetString().ShouldBe(row.Date.ToString("yyyy-MM-dd"));
        }
        else
        {
            fold.GetProperty("fx").ValueKind.ShouldBe(JsonValueKind.Null);
        }

        if (value is { } amount)
        {
            fold.GetProperty("value").GetDecimal().ShouldBe(amount);
        }
        else
        {
            fold.GetProperty("value").ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }
}

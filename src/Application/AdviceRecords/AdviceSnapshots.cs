using System.Text.Json;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R27, §6: what a read returned, kept as JSON in the names of the API and read back in the same
/// shape.</summary>
internal static class AdviceSnapshots
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Write<T>(T item) => JsonSerializer.Serialize(item, Options);

    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;
}

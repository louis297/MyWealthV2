namespace MyWealthV2.Application.FunctionalTests.Reports;

internal static class RequestErrorAssertions
{
    /// <summary>The 400 names one field, with one message.</summary>
    public static void ShouldBeError(this Dictionary<string, string[]> errors, string key, string message)
    {
        errors.Keys.ShouldBe([key]);
        errors[key].ShouldBe([message]);
    }
}

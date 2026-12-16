namespace MyWealthV2.Application.Reports;

/// <summary>Compliance-role R13: the permission to request and to read a report.</summary>
public static class ReportPermissions
{
    public static string ReadPolicy(string code, string scope) => throw new NotImplementedException();

    public static string CreatePolicy(string code, string scope) => throw new NotImplementedException();

    public static bool ReadsSomeOf(string scope, Func<string, bool> holds) => throw new NotImplementedException();

    public static bool CreatesSomeOf(string scope, Func<string, bool> holds) => throw new NotImplementedException();
}

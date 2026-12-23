using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Application.Reports.DueDiligenceRegister;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// Compliance-role R13: the permission to request and to read a report. A report may name a permission of its own,
/// beside its scope; every other report takes the two policies of its scope (<see cref="ReportScopes"/>).
/// </summary>
public static class ReportPermissions
{
    private static readonly IReadOnlyDictionary<string, (string Scope, string Policy)> Own =
        new Dictionary<string, (string Scope, string Policy)>(StringComparer.Ordinal)
        {
            [DueDiligenceRegisterBinder.Code] = (ReportScopes.Tenant, Policies.DueDiligenceRegister),
            // Advice-document R2: who reads the advice of a Customer reads its document.
            [CustomerAdviceDocumentReportRequests.ReportCode] = (ReportScopes.Customer, Policies.AdviceRead)
        };

    /// <summary>The permission of a report of its own, or null when it takes the policies of its scope.</summary>
    public static string? OwnPolicy(string code) => Own.TryGetValue(code, out var own) ? own.Policy : null;

    public static string ReadPolicy(string code, string scope) => OwnPolicy(code) ?? ReportScopes.ReadPolicy(scope);

    public static string CreatePolicy(string code, string scope) => OwnPolicy(code) ?? ReportScopes.CreatePolicy(scope);

    /// <summary>Whether a caller who holds what <paramref name="holds"/> says reads some report of
    /// <paramref name="scope"/>.</summary>
    public static bool ReadsSomeOf(string scope, Func<string, bool> holds) =>
        holds(ReportScopes.ReadPolicy(scope)) || OwnOf(scope).Any(holds);

    /// <summary>Whether a caller who holds what <paramref name="holds"/> says requests some report of
    /// <paramref name="scope"/>.</summary>
    public static bool CreatesSomeOf(string scope, Func<string, bool> holds) =>
        holds(ReportScopes.CreatePolicy(scope)) || OwnOf(scope).Any(holds);

    /// <summary>Whether a row of report <paramref name="code"/> is hidden from the caller: a report with a permission of
    /// its own that the caller does not hold, whose rows answer 404 as a row that is not theirs.</summary>
    public static bool HidesRowsOf(string code, Func<string, bool> holds) =>
        OwnPolicy(code) is { } policy && !holds(policy);

    private static IEnumerable<string> OwnOf(string scope) =>
        Own.Values.Where(own => own.Scope == scope).Select(own => own.Policy);
}

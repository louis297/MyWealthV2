using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Application.Tenants;

/// <summary>Account-monitoring R30: one whole number per band of risk rating.</summary>
public sealed record TenantBandNumbersDto(int Low, int Medium, int High);

/// <summary>Account-monitoring R30, R33; tenants R29: <c>monitoring</c> on the tenant item.</summary>
public sealed record TenantMonitoringDto(
    IReadOnlyList<string> Rules,
    TenantBandNumbersDto ExpectedDepositsPercent,
    TenantBandNumbersDto InAndOutDays,
    int InAndOutPercent,
    TenantBandNumbersDto NewPayeeDays);

/// <summary>
/// Account-monitoring R30: <c>monitoring</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read as a JSON value so
/// that every wrong shape is refused at <c>errors.Monitoring</c>: an object with exactly <c>rules</c>,
/// <c>expectedDepositsPercent</c>, <c>inAndOutDays</c>, <c>inAndOutPercent</c> and <c>newPayeeDays</c>. The members are
/// read without regard to case, as every field of those writes; the names of the rules are not.
/// </summary>
public static class MonitoringSettingsRule
{
    private static readonly string[] Members =
        ["rules", "expectedDepositsPercent", "inAndOutDays", "inAndOutPercent", "newPayeeDays"];

    private static readonly string[] Bands = ["low", "medium", "high"];

    /// <summary>True when <paramref name="monitoring"/> is left out, null, or of the shape of R30.</summary>
    public static bool IsShape(JsonElement? monitoring) =>
        monitoring is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The settings <paramref name="monitoring"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static MonitoringSettings? Parse(JsonElement? monitoring) =>
        monitoring is { ValueKind: not JsonValueKind.Null } value && Read(value) is { } settings ? settings : null;

    /// <summary>R33: whether <paramref name="currentUser"/> reads <c>monitoring</c> on the tenant item.</summary>
    public static bool Reads(ICurrentUser currentUser) =>
        currentUser.Role is { } role
        && (RolePermissions.Has(role, Policies.TenantsManage) || RolePermissions.Has(role, Policies.MonitoringAlertsManage));

    public static TenantMonitoringDto ToDto(MonitoringSettings settings) =>
        new(
            settings.Rules.Select(rule => rule.ToString()).ToList(),
            Numbers(settings.ExpectedDepositsPercent),
            Numbers(settings.InAndOutDays),
            settings.InAndOutPercent,
            Numbers(settings.NewPayeeDays));

    private static TenantBandNumbersDto Numbers(BandNumbers numbers) => new(numbers.Low, numbers.Medium, numbers.High);

    private static MonitoringSettings? Read(JsonElement value)
    {
        return null;
#pragma warning disable CS0162
        if (Exactly(value, Members) is not { } members)
        {
            return null;
        }

        var rulesValue = members["rules"];
        if (rulesValue.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var rules = new List<MonitoringRule>();
        foreach (var name in rulesValue.EnumerateArray())
        {
            var rule = MonitoringSettings.CheckRules.FirstOrDefault(
                candidate => name.ValueKind == JsonValueKind.String && name.GetString() == candidate.ToString(),
                (MonitoringRule)(-1));
            if (rule == (MonitoringRule)(-1) || rules.Contains(rule))
            {
                return null;
            }

            rules.Add(rule);
        }

        if (BandsOf(members["expectedDepositsPercent"]) is not { } percent
            || BandsOf(members["inAndOutDays"]) is not { } inAndOutDays
            || Whole(members["inAndOutPercent"]) is not { } inAndOutPercent
            || BandsOf(members["newPayeeDays"]) is not { } newPayeeDays)
        {
            return null;
        }

        try
        {
            return MonitoringSettings.Create(rules, percent, inAndOutDays, inAndOutPercent, newPayeeDays);
        }
        catch (DomainException)
        {
            return null;
        }
    }

    private static BandNumbers? BandsOf(JsonElement value)
    {
        if (Exactly(value, Bands) is not { } members
            || Whole(members["low"]) is not { } low
            || Whole(members["medium"]) is not { } medium
            || Whole(members["high"]) is not { } high)
        {
            return null;
        }

        return new BandNumbers(low, medium, high);
    }

    private static int? Whole(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    /// <summary>The members of an object that has each of <paramref name="names"/> once, without regard to case, and no
    /// other; else null.</summary>
    private static Dictionary<string, JsonElement>? Exactly(JsonElement value, IReadOnlyCollection<string> names)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = value.EnumerateObject().ToList();
        if (properties.Count != names.Count
            || names.Any(name => properties.Count(property =>
                string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) != 1))
        {
            return null;
        }

        return names.ToDictionary(
            name => name,
            name => properties.Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value);
    }
}

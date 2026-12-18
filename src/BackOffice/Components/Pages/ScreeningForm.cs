namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence "Screening" (BO-D10 to BO-D12): the group's fields, its notices and its body.</summary>
public sealed class ScreeningForm
{
    public const string WaitsWithNoProvider =
        "With no provider, a record is approved only after a person of the firm has recorded a search of their own for every person on it.";

    public const string NoRepeatWithNoProvider = "With no provider nobody is screened again.";

    private ScreeningForm(ProviderChoice provider) => Provider = provider;

    public ProviderChoice Provider { get; }

    public bool ApprovalWaits { get; set; }

    public int? RepeatDays { get; set; }

    /// <summary>The group set from the item; a missing member reads as the starting values (due-diligence-screening R6).</summary>
    public static ScreeningForm From(ScreeningSettingsItem? item, IReadOnlyList<ScreeningConnectionItem> connections)
    {
        var settings = item ?? new ScreeningSettingsItem(null, true, 30);
        var choice = new ProviderChoice(
            ProviderKind.Screening,
            connections.Select(connection => new ProviderConnection(connection.Name, connection.Country, connection.CountryName)).ToList(),
            settings.Connection);
        return new ScreeningForm(choice) { ApprovalWaits = settings.ApprovalWaits, RepeatDays = settings.RepeatDays };
    }

    /// <summary>The notices of the choices as they are, in the order of the spec.</summary>
    public IReadOnlyList<string> Notices
    {
        get
        {
            var notices = new List<string>();
            if (Provider.IsNone && ApprovalWaits)
            {
                notices.Add(WaitsWithNoProvider);
            }

            if (Provider.IsNone && RepeatDays is not null)
            {
                notices.Add(NoRepeatWithNoProvider);
            }

            if (Provider.NotConfiguredNotice is { } notice)
            {
                notices.Add(notice);
            }

            return notices;
        }
    }

    public bool CanSave => DueDiligenceLimits.RepeatDays.Holds(RepeatDays);

    public ScreeningSettingsInput ToBody() =>
        new(Provider.ToBody(), ApprovalWaits, DueDiligenceLimits.RepeatDays.Clamp(RepeatDays));
}

/// <summary>Back-office-due-diligence "Identity checks" (BO-D12, BO-D13).</summary>
public sealed class IdentityChecksForm
{
    private IdentityChecksForm(ProviderChoice provider) => Provider = provider;

    public ProviderChoice Provider { get; }

    public static IdentityChecksForm From(IdentityChecksItem? item, IReadOnlyList<IdentityCheckConnectionItem> connections) =>
        new(new ProviderChoice(
            ProviderKind.IdentityCheck,
            connections.Select(connection => new ProviderConnection(connection.Name, connection.Country, connection.CountryName)).ToList(),
            item?.Connection));

    public IReadOnlyList<string> Notices => Provider.NotConfiguredNotice is { } notice ? [notice] : [];

    public IdentityChecksInput ToBody() => new(Provider.ToBody());
}

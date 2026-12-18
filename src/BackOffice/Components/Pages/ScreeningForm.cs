namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-due-diligence "Screening" (BO-D10 to BO-D12): the group's fields, its notices and its body.</summary>
public sealed class ScreeningForm
{
    private ScreeningForm(ProviderChoice provider) => Provider = provider;

    public ProviderChoice Provider { get; }

    public bool ApprovalWaits { get; set; }

    public int? RepeatDays { get; set; }

    public static ScreeningForm From(ScreeningSettingsItem? item, IReadOnlyList<ScreeningConnectionItem> connections) =>
        new(new ProviderChoice(ProviderKind.Screening, [], null));

    /// <summary>The notices of the choices as they are, in the order of the spec.</summary>
    public IReadOnlyList<string> Notices => [];

    public bool CanSave => false;

    public ScreeningSettingsInput ToBody() => new(null, false, null);
}

/// <summary>Back-office-due-diligence "Identity checks" (BO-D12, BO-D13).</summary>
public sealed class IdentityChecksForm
{
    private IdentityChecksForm(ProviderChoice provider) => Provider = provider;

    public ProviderChoice Provider { get; }

    public static IdentityChecksForm From(IdentityChecksItem? item, IReadOnlyList<IdentityCheckConnectionItem> connections) =>
        new(new ProviderChoice(ProviderKind.IdentityCheck, [], null));

    public IReadOnlyList<string> Notices => [];

    public IdentityChecksInput ToBody() => new(null);
}

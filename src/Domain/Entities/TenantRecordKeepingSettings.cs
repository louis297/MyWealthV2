using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>Due-diligence-file-and-register R11: the stored record keeping settings of a <see cref="Tenant"/>, one row of
/// a table of their own.</summary>
public class TenantRecordKeepingSettings
{
    private TenantRecordKeepingSettings()
    {
    }

    public int RetentionYears { get; private set; }

    public int ReviewOverdueDays { get; private set; }

    /// <summary>The settings the row holds.</summary>
    public RecordKeepingSettings Settings => RecordKeepingSettings.Create(RetentionYears, ReviewOverdueDays);

    internal static TenantRecordKeepingSettings From(RecordKeepingSettings settings)
    {
        var row = new TenantRecordKeepingSettings();
        row.Apply(settings);
        return row;
    }

    internal void Apply(RecordKeepingSettings settings)
    {
        RetentionYears = settings.RetentionYears;
        ReviewOverdueDays = settings.ReviewOverdueDays;
    }
}

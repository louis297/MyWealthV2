namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-enhanced R1.</summary>
public static class ApproveEnhancedPermission
{
    public static bool Refuses(string? level, Func<string, bool> holds) => false;
}

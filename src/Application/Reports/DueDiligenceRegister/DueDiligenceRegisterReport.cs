namespace MyWealthV2.Application.Reports.DueDiligenceRegister;

/// <summary>Due-diligence-file-and-register R44 to R48: the words of the register. The one place they are chosen; it
/// forms no figure and compares nothing. No I/O.</summary>
public static class DueDiligenceRegisterReport
{
    public const string Title = "Due Diligence Register";

    public static DueDiligenceRegisterContent Build(DueDiligenceRegisterRead read) =>
        new(Title, [], [], string.Empty, string.Empty);
}

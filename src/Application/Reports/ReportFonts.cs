using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The fonts of every PDF report: Lato, which QuestPDF carries, and behind it Noto Sans SC Regular and Bold (the subset
/// fonts of Noto CJK, SIL Open Font License 1.1, <c>Reports/Fonts</c>), embedded in this assembly, for a name or a memo in Chinese or Japanese characters. A character
/// that neither has, such as Korean Hangul, an emoji or the bullet of a list from Word, prints as a small box with a question mark: by default
/// QuestPDF would refuse the whole text, and one pasted character would stop the report for good. The font is registered once
/// per process, from the assembly, so that <c>webapi</c>, <c>worker</c> and the tests draw the same glyphs whatever is
/// installed on the machine.
/// </summary>
public static class ReportFonts
{
    public const string Primary = "Lato";

    public const string Fallback = "Noto Sans SC";

    private static readonly string[] Resources = ["MyWealthV2.Reports.NotoSansSC-Regular.otf", "MyWealthV2.Reports.NotoSansSC-Bold.otf"];

    private static readonly Lazy<bool> Registered = new(() =>
    {
        foreach (var resource in Resources)
        {
            using var font = typeof(ReportFonts).Assembly.GetManifestResourceStream(resource)
                             ?? throw new InvalidOperationException($"The font {resource} is not embedded.");
            FontManager.RegisterFontFromStream(font);
        }

        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
        return true;
    }, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>The text style of a page of a report: Lato, then Noto Sans SC for a glyph Lato does not have.</summary>
    public static TextStyle Apply(TextStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _ = Registered.Value;
        return style.FontFamily(Primary, Fallback);
    }
}

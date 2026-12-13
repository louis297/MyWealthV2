using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R16: the first bytes of a JPEG, a PNG and a PDF. The platform reads nothing else of a
/// file: it does not open, resize or convert it (R17).</summary>
public static class FileSignature
{
    public const string ContentMessage = "The file is not of the declared type.";

    public const string EmptyMessage = "Content must not be empty.";




    /// <summary>One of the three content types of a copy, without its parameters; <c>null</c> for any other.</summary>
    public static string? ContentTypeOf(string? header) => throw new NotImplementedException();

    /// <summary>Whether <paramref name="bytes"/> begin as <paramref name="contentType"/> says.</summary>
    public static bool Matches(string contentType, ReadOnlySpan<byte> bytes) => throw new NotImplementedException();
}

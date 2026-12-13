using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R16: the first bytes of a JPEG, a PNG and a PDF. The platform reads nothing else of a
/// file: it does not open, resize or convert it (R17).</summary>
public static class FileSignature
{
    public const string ContentMessage = "The file is not of the declared type.";

    public const string EmptyMessage = "Content must not be empty.";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly byte[] Pdf = "%PDF-"u8.ToArray();

    /// <summary>One of the three content types of a copy, without its parameters; <c>null</c> for any other.</summary>
    public static string? ContentTypeOf(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
        {
            return null;
        }

        var mediaType = header.Split(';', 2)[0].Trim().ToLowerInvariant();
        return IdentityDocumentFile.ContentTypes.Contains(mediaType) ? mediaType : null;
    }

    /// <summary>Whether <paramref name="bytes"/> begin as <paramref name="contentType"/> says.</summary>
    public static bool Matches(string contentType, ReadOnlySpan<byte> bytes) => contentType switch
    {
        IdentityDocumentFile.Jpeg => bytes.StartsWith(Jpeg),
        IdentityDocumentFile.Png => bytes.StartsWith(Png),
        IdentityDocumentFile.Pdf => bytes.StartsWith(Pdf),
        _ => false
    };
}

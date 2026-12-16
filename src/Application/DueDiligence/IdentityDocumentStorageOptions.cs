namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R18: the three host settings of the document store, on <c>webapi</c>.</summary>
public sealed class IdentityDocumentStorageOptions
{
    public const string SectionName = "DueDiligence:Documents";

    public const string UploadEnabledKey = SectionName + ":" + nameof(UploadEnabled);

    public const string StorageRootKey = SectionName + ":" + nameof(StorageRoot);

    public const string MaxFileBytesKey = SectionName + ":" + nameof(MaxFileBytes);

    /// <summary>Due-diligence-file-and-register R16: the most bytes of copies one archive of a file holds.</summary>
    public const string MaxArchiveBytesKey = SectionName + ":" + nameof(MaxArchiveBytes);

    public const int DefaultMaxFileBytes = 10_485_760;

    public const long DefaultMaxArchiveBytes = 209_715_200;

    public const long SmallestMaxArchiveBytes = 1_048_576;

    public const long LargestMaxArchiveBytes = 1_073_741_824;

    public const int LargestMaxFileBytes = 26_214_400;

    /// <summary>Unset means <c>false</c>: a host that forgot the key stores no identity document.</summary>
    public bool UploadEnabled { get; set; }

    public string? StorageRoot { get; set; }

    public int MaxFileBytes { get; set; } = DefaultMaxFileBytes;

    /// <summary>Due-diligence-file-and-register R16: the stored sizes of the copies of one archive add up to at most this.</summary>
    public long MaxArchiveBytes { get; set; } = DefaultMaxArchiveBytes;

    /// <summary>The key of a store under <paramref name="tenantPublicId"/> for the copy <paramref name="filePublicId"/>.</summary>
    public static string KeyOf(Guid tenantPublicId, Guid filePublicId) => $"{tenantPublicId:D}/{filePublicId:D}";

    /// <summary>R18: throws, naming the key, when the upload is on with no <see cref="StorageRoot"/>, or when
    /// <see cref="MaxFileBytes"/> is out of its range; <c>webapi</c> then stops before it listens.</summary>
    public static void EnsureValid(IdentityDocumentStorageOptions options)
    {
        if (options.UploadEnabled && string.IsNullOrWhiteSpace(options.StorageRoot))
        {
            throw new InvalidOperationException(
                $"{UploadEnabledKey} is on and {StorageRootKey} is not set. Set the folder of the document store, or turn the upload off.");
        }

        if (options.MaxFileBytes is < 1 or > LargestMaxFileBytes)
        {
            throw new InvalidOperationException(
                $"{MaxFileBytesKey} must be from 1 to {LargestMaxFileBytes}.");
        }

        // Due-diligence-file-and-register R16.
        if (options.MaxArchiveBytes is < SmallestMaxArchiveBytes or > LargestMaxArchiveBytes)
        {
            throw new InvalidOperationException(
                $"{MaxArchiveBytesKey} must be from {SmallestMaxArchiveBytes} to {LargestMaxArchiveBytes}.");
        }
    }
}

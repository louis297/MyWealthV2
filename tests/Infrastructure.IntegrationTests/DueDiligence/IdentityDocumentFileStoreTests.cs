using Microsoft.Extensions.Options;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Infrastructure.DueDiligence;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.DueDiligence;

/// <summary>Due-diligence-evidence §7.1: the document store on a folder.</summary>
[Parallelizable]
public class IdentityDocumentFileStoreTests
{
    private static readonly Guid Tenant = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid File1 = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private string _root = null!;

    [SetUp]
    public void CreateRoot() => _root = Directory.CreateTempSubdirectory("mywealth-identity-documents-").FullName;

    [TearDown]
    public void DeleteRoot()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Test]
    public void TheKey_IsTheTenantAndTheFile_InTheDFormat()
    {
        IdentityDocumentStorageOptions.KeyOf(Tenant, File1)
            .ShouldBe("11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222");
    }

    [Test]
    public async Task Save_WritesUnderTheTenantFolder_ReadReturnsTheBytes_AndDeleteRemovesThem()
    {
        var store = Store(_root);
        var key = IdentityDocumentStorageOptions.KeyOf(Tenant, File1);
        byte[] bytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

        await store.SaveAsync(key, bytes, CancellationToken.None);

        var path = Path.Combine(_root, Tenant.ToString("D"), File1.ToString("D"));
        File.Exists(path).ShouldBeTrue();
        (await File.ReadAllBytesAsync(path)).ShouldBe(bytes);
        (await store.OpenReadAsync(key, CancellationToken.None)).ShouldBe(bytes);

        await store.DeleteIfExistsAsync(key, CancellationToken.None);

        File.Exists(path).ShouldBeFalse();
        (await store.OpenReadAsync(key, CancellationToken.None)).ShouldBeNull();
        await store.DeleteIfExistsAsync(key, CancellationToken.None);
    }

    [Test]
    public async Task AMissingKey_ReadsAsNothing()
    {
        (await Store(_root).OpenReadAsync(IdentityDocumentStorageOptions.KeyOf(Tenant, File1), CancellationToken.None))
            .ShouldBeNull();
    }

    [TestCase("")]
    [TestCase("11111111-1111-1111-1111-111111111111")]
    [TestCase("11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222.jpg")]
    [TestCase("11111111-1111-1111-1111-111111111111/22222222222222222222222222222222")]
    [TestCase("11111111-1111-1111-1111-111111111111/../22222222-2222-2222-2222-222222222222")]
    [TestCase("../11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222")]
    [TestCase("/11111111-1111-1111-1111-111111111111/22222222-2222-2222-2222-222222222222")]
    [TestCase("11111111-1111-1111-1111-111111111111\\22222222-2222-2222-2222-222222222222")]
    [TestCase("a/b/c")]
    public async Task AKeyOfAnotherShape_IsRefused_AndNothingIsWritten(string key)
    {
        var store = Store(_root);

        await Should.ThrowAsync<ArgumentException>(() => store.SaveAsync(key, [1], CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() => store.OpenReadAsync(key, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() => store.DeleteIfExistsAsync(key, CancellationToken.None));
        Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task AnUnsetRoot_IsRefused_NamingTheKey(string? root)
    {
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => Store(root).SaveAsync(
            IdentityDocumentStorageOptions.KeyOf(Tenant, File1), [1], CancellationToken.None));

        exception.Message.ShouldContain("DueDiligence:Documents:StorageRoot");
    }

    [Test]
    public void TheSettings_UploadOnWithoutARoot_OrAMaxOutOfRange_AreRefused_NamingTheKey()
    {
        Should.Throw<InvalidOperationException>(() => IdentityDocumentStorageOptions.EnsureValid(
                new IdentityDocumentStorageOptions { UploadEnabled = true, StorageRoot = " " }))
            .Message.ShouldContain("DueDiligence:Documents:StorageRoot");
        foreach (var max in new[] { 0, 26_214_401 })
        {
            Should.Throw<InvalidOperationException>(() => IdentityDocumentStorageOptions.EnsureValid(
                    new IdentityDocumentStorageOptions { UploadEnabled = true, StorageRoot = _root, MaxFileBytes = max }))
                .Message.ShouldContain("DueDiligence:Documents:MaxFileBytes");
        }
    }

    [Test]
    public void TheSettings_UploadOffWithoutARoot_OrAtTheBoundsOfTheMax_AreAccepted()
    {
        IdentityDocumentStorageOptions.EnsureValid(new IdentityDocumentStorageOptions());
        IdentityDocumentStorageOptions.EnsureValid(
            new IdentityDocumentStorageOptions { UploadEnabled = true, StorageRoot = _root, MaxFileBytes = 1 });
        IdentityDocumentStorageOptions.EnsureValid(
            new IdentityDocumentStorageOptions { UploadEnabled = true, StorageRoot = _root, MaxFileBytes = 26_214_400 });
        new IdentityDocumentStorageOptions().MaxFileBytes.ShouldBe(10_485_760);
        new IdentityDocumentStorageOptions().UploadEnabled.ShouldBeFalse();
    }

    private static IdentityDocumentFileStore Store(string? root) =>
        new(Options.Create(new IdentityDocumentStorageOptions { StorageRoot = root }));
}

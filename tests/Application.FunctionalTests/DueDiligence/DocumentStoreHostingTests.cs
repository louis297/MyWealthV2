using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Hosting;
using MyWealthV2.Application.FunctionalTests.Infrastructure;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-evidence R18: webapi stops at start-up on settings of the document store it cannot use, and
/// says which key.</summary>
public class DocumentStoreHostingTests
{
    [Test]
    public void TheUploadOn_WithoutAStorageRoot_StopsWebApi()
    {
        using var factory = new WebApiFactory(FunctionalTestSetup.ConnectionString, settings: new Dictionary<string, string>
        {
            [IdentityDocumentStorageOptions.UploadEnabledKey] = "true",
            [IdentityDocumentStorageOptions.StorageRootKey] = ""
        });

        StartupFailure.Capture(factory).ShouldContain(IdentityDocumentStorageOptions.StorageRootKey);
    }

    [TestCase("0")]
    [TestCase("26214401")]
    public void AMaxFileBytesOutOfRange_StopsWebApi(string max)
    {
        using var factory = new WebApiFactory(FunctionalTestSetup.ConnectionString, settings: new Dictionary<string, string>
        {
            [IdentityDocumentStorageOptions.MaxFileBytesKey] = max
        });

        StartupFailure.Capture(factory).ShouldContain(IdentityDocumentStorageOptions.MaxFileBytesKey);
    }

    // Due-diligence-file-and-register R16: the limit of an archive, from 1 MiB to 1 GiB.
    [TestCase("1048575")]
    [TestCase("1073741825")]
    [TestCase("0")]
    public void AMaxArchiveBytesOutOfRange_StopsWebApi(string max)
    {
        using var factory = new WebApiFactory(FunctionalTestSetup.ConnectionString, settings: new Dictionary<string, string>
        {
            [IdentityDocumentStorageOptions.MaxArchiveBytesKey] = max
        });

        StartupFailure.Capture(factory).ShouldContain(IdentityDocumentStorageOptions.MaxArchiveBytesKey);
    }
}

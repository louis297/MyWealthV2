using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-evidence R16: a copy is of its declared type by its first bytes.</summary>
public class FileSignatureTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];
    private static readonly byte[] Pdf = "%PDF-1.7\n"u8.ToArray();

    [Test]
    public void TheThreeSignatures_MatchTheirType()
    {
        FileSignature.Matches("image/jpeg", Jpeg).ShouldBeTrue();
        FileSignature.Matches("image/png", Png).ShouldBeTrue();
        FileSignature.Matches("application/pdf", Pdf).ShouldBeTrue();
    }

    [Test]
    public void APngDeclaredAsAJpeg_DoesNotMatch()
    {
        FileSignature.Matches("image/jpeg", Png).ShouldBeFalse();
        FileSignature.Matches("image/png", Jpeg).ShouldBeFalse();
    }

    [Test]
    public void ATextFileDeclaredAsAPdf_DoesNotMatch()
    {
        FileSignature.Matches("application/pdf", "Jordan Lee, passport LM654321"u8).ShouldBeFalse();
        FileSignature.Matches("application/pdf", "%PDF"u8).ShouldBeFalse();
    }

    [Test]
    public void AnEmptyBody_MatchesNothing()
    {
        FileSignature.Matches("image/jpeg", []).ShouldBeFalse();
        FileSignature.Matches("image/png", []).ShouldBeFalse();
        FileSignature.Matches("application/pdf", []).ShouldBeFalse();
    }

    [TestCase("image/jpeg", "image/jpeg")]
    [TestCase("IMAGE/PNG", "image/png")]
    [TestCase("application/pdf; charset=binary", "application/pdf")]
    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase("image/gif", null)]
    [TestCase("text/plain", null)]
    [TestCase("multipart/form-data; boundary=x", null)]
    public void TheContentType_IsOneOfThree_WithoutItsParameters(string? header, string? contentType)
    {
        FileSignature.ContentTypeOf(header).ShouldBe(contentType);
    }
}

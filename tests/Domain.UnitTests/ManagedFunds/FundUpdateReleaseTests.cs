using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.DealingFixtures;

namespace MyWealthV2.Domain.UnitTests.ManagedFunds;

/// <summary>Fund-update R40, R41 (docs/features/fund-update.md): a release is current until another replaces it or a person withdraws
/// it.</summary>
public class FundUpdateReleaseTests
{
    private static readonly DateOnly QuarterEnd = new(2028, 3, 31);
    private static readonly DateTimeOffset Now = new(2028, 4, 3, 2, 40, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(1);

    private static FundUpdateRelease Release() => FundUpdateRelease.Of(Fund(), QuarterEnd, 77, 41, "Alex Admin", Now);

    [Test]
    public void ARelease_IsCurrent()
    {
        var release = Release();

        (release.TenantId, release.ManagedFundId, release.QuarterEnd, release.ReportExecutionId).ShouldBe((TenantId, FundId, QuarterEnd, 77));
        (release.ReleasedByUserId, release.ReleasedByName, release.ReleasedAt, release.IsCurrent).ShouldBe((41, "Alex Admin", Now, true));
        release.PublicId.ShouldNotBe(Guid.Empty);
        Should.Throw<DomainException>(() => FundUpdateRelease.Of(Fund(), QuarterEnd.AddDays(-1), 77, 41, "Alex Admin", Now));
    }

    [Test]
    public void AReplacedRelease_IsKept_AndEndsOnce()
    {
        var release = Release();

        release.Replace(Later);

        (release.IsCurrent, release.ReplacedAt, release.WithdrawnAt).ShouldBe((false, Later, null));
        Should.Throw<DomainException>(() => release.Replace(Later));
        Should.Throw<DomainException>(() => release.Withdraw("A reason.", 42, "Bo Admin", Later));
    }

    [Test]
    public void AWithdrawnRelease_HasItsReason_AndEndsOnce()
    {
        var release = Release();

        release.Withdraw("  The description named the wrong objective. ", 42, "Bo Admin", Later);

        (release.IsCurrent, release.WithdrawnReason, release.WithdrawnByUserId, release.WithdrawnByName, release.WithdrawnAt, release.ReplacedAt)
            .ShouldBe((false, "The description named the wrong objective.", 42, "Bo Admin", Later, null));
        Should.Throw<DomainException>(() => release.Withdraw("Again.", 42, "Bo Admin", Later));
        Should.Throw<DomainException>(() => release.Replace(Later));
    }

    [TestCase(null, false)]
    [TestCase("  ", false)]
    [TestCase("x", true)]
    [TestCase(500, true)]
    [TestCase(501, false)]
    public void AReason_HasOneTo500Characters(object? text, bool accepted)
    {
        var reason = text is int length ? new string('x', length) : (string?)text;
        var release = Release();

        FundUpdateRelease.IsReason(reason).ShouldBe(accepted);
        if (accepted)
        {
            release.Withdraw(reason, 42, "Bo Admin", Later);
        }
        else
        {
            Should.Throw<DomainException>(() => release.Withdraw(reason, 42, "Bo Admin", Later)).Message.ShouldBe("Reason must be 1 to 500 characters.");
        }

        release.IsCurrent.ShouldBe(!accepted);
    }
}

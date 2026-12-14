using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>
/// Due-diligence-enhanced R1: an approval at the level Enhanced takes <c>due-diligence.approve-enhanced</c> besides
/// <c>due-diligence.approve</c>, decided from the caller and the body. No role holds the first and not the second today,
/// so the check is proved here, below HTTP, with a caller of such a later grant.
/// </summary>
public class ApproveEnhancedPermissionTests
{
    private static bool ApproverOnly(string policy) => policy == Policies.DueDiligenceApprove;

    private static bool ApproverOfBothLevels(string policy) =>
        policy is Policies.DueDiligenceApprove or Policies.DueDiligenceApproveEnhanced;

    [Test]
    public void ACallerWithoutThePermission_IsRefusedAtTheEnhancedLevel_AndNotAtTheStandardLevel()
    {
        ApproveEnhancedPermission.Refuses("Enhanced", ApproverOnly).ShouldBeTrue();
        ApproveEnhancedPermission.Refuses("Standard", ApproverOnly).ShouldBeFalse();
    }

    [Test]
    public void ACallerWithThePermission_IsRefusedAtNeitherLevel()
    {
        ApproveEnhancedPermission.Refuses("Enhanced", ApproverOfBothLevels).ShouldBeFalse();
        ApproveEnhancedPermission.Refuses("Standard", ApproverOfBothLevels).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("Simplified")]
    public void ALevelThatIsNotEnhanced_IsLeftToTheValidator(string? level)
    {
        ApproveEnhancedPermission.Refuses(level, ApproverOnly).ShouldBeFalse();
    }
}

using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-review R38: a reason is read by whoever may read the fact behind it. Every TenantAdmin holds
/// both permissions today and an Adviser neither, so a caller with one is proved below HTTP.</summary>
public class ReviewReasonAccessTests
{
    private static readonly ReviewReasonKind[] Everyone =
    [
        ReviewReasonKind.ScheduledReview,
        ReviewReasonKind.TaxResidencyChanged,
        ReviewReasonKind.BankAccountName,
        ReviewReasonKind.EvidenceWithdrawn,
        ReviewReasonKind.RaisedByPerson,
        // Due-diligence-reliance R21: read as EvidenceWithdrawn is.
        ReviewReasonKind.RelianceEnded
    ];

    private static Func<string, bool> Holds(params string[] policies) => policies.Contains;

    [Test]
    public void ACallerWithNeither_ReadsTheSixKindsOfEveryone()
    {
        ReviewReasonAccess.Readable(Holds()).ShouldBe(Everyone);
    }

    [Test]
    public void ACallerWhoScreens_AlsoReadsAMatch()
    {
        ReviewReasonAccess.Readable(Holds(Policies.DueDiligenceScreen))
            .ShouldBe(Everyone.Append(ReviewReasonKind.ScreeningMatch).Order());
    }

    [Test]
    public void ACallerWhoApproves_AlsoReadsARatingThatLeftTheList()
    {
        ReviewReasonAccess.Readable(Holds(Policies.DueDiligenceApprove))
            .ShouldBe(Everyone.Append(ReviewReasonKind.RiskRatingNotOnList).Order());
    }

    [Test]
    public void ACallerWhoReadsAlerts_AlsoReadsTheReasonOfAnAlertThatWasNotExplained()
    {
        ReviewReasonAccess.Readable(Holds(Policies.MonitoringAlertsManage))
            .ShouldBe(Everyone.Append(ReviewReasonKind.MonitoringAlert).Order());
    }

    [Test]
    public void ACallerWithTheThree_ReadsEveryKind()
    {
        ReviewReasonAccess.Readable(Holds(Policies.DueDiligenceScreen, Policies.DueDiligenceApprove, Policies.MonitoringAlertsManage))
            .ShouldBe(Enum.GetValues<ReviewReasonKind>());
    }

    [Test]
    public void TheRolesOfToday_ReadAsTheRuleSays()
    {
        ReviewReasonAccess.Readable(policy => RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false))
            .ShouldBe(Enum.GetValues<ReviewReasonKind>());
        ReviewReasonAccess.Readable(policy => RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false))
            .ShouldBe(Everyone);
    }
}

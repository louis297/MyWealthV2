using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.DueDiligence;

/// <summary>Due-diligence-screening R1: a match of a hit on a sanctions list also takes <c>customers.restrict</c>. No
/// role holds <c>due-diligence.screen</c> without it today, so the check is proved below HTTP.</summary>
public class SanctionsMatchPermissionTests
{
    private static Func<string, bool> Holds(params string[] policies) => policies.Contains;

    [Test]
    public void ACallerWithoutRestrict_IsRefused_ForASanctionsHit()
    {
        SanctionsMatchPermission.Refuses(ScreeningHitKind.Sanctions, Holds(Policies.DueDiligenceScreen)).ShouldBeTrue();
    }

    [Test]
    public void ACallerWithoutRestrict_PassesForAPoliticallyExposedPersonHit()
    {
        SanctionsMatchPermission.Refuses(ScreeningHitKind.PoliticallyExposedPerson, Holds(Policies.DueDiligenceScreen)).ShouldBeFalse();
    }

    [Test]
    public void ACallerWithRestrict_Passes()
    {
        SanctionsMatchPermission.Refuses(ScreeningHitKind.Sanctions, Holds(Policies.DueDiligenceScreen, Policies.CustomersRestrict))
            .ShouldBeFalse();
    }
}

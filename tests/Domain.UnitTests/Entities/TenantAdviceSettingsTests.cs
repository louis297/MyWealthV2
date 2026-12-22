using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Advice-assignments R12: the advice settings of a Tenant.</summary>
public class TenantAdviceSettingsTests
{
    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));

    [Test]
    public void ANewTenant_AssignsWithoutAdvice_AndHas12Months()
    {
        var advice = NewTenant().Advice;

        advice.AssignmentNeedsAdvice.ShouldBeFalse();
        advice.AdviceMonths.ShouldBe(12);
    }

    [TestCase(true, 1)]
    [TestCase(true, 120)]
    [TestCase(false, 6)]
    public void SetAdvice_ReplacesBoth(bool needsAdvice, int months)
    {
        var tenant = NewTenant();

        tenant.SetAdvice(AdviceSettings.Create(needsAdvice, months));

        tenant.Advice.AssignmentNeedsAdvice.ShouldBe(needsAdvice);
        tenant.Advice.AdviceMonths.ShouldBe(months);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(121)]
    public void AdviceMonths_OutsideTheirRange_AreRefused(int months)
    {
        Should.Throw<DomainException>(() => AdviceSettings.Create(true, months)).Message.ShouldBe(AdviceSettings.ShapeMessage);
    }
}

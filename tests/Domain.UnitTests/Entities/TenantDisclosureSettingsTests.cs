using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Advice-disclosure R30: the disclosure setting of a Tenant.</summary>
public class TenantDisclosureSettingsTests
{
    [Test]
    public void ANewTenant_HasItOff_AndSetDisclosureReplacesIt_WithoutAnEvent()
    {
        var tenant = Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));
        var events = tenant.DomainEvents.Count;

        tenant.Disclosure.ShouldBe(new DisclosureSettings(false));

        tenant.SetDisclosure(new DisclosureSettings(true));
        tenant.Disclosure.AdviceNeedsDisclosure.ShouldBeTrue();
        tenant.Advice.AssignmentNeedsAdvice.ShouldBeFalse();

        tenant.SetDisclosure(DisclosureSettings.Starting);
        tenant.Disclosure.AdviceNeedsDisclosure.ShouldBeFalse();
        tenant.DomainEvents.Count.ShouldBe(events);
    }
}

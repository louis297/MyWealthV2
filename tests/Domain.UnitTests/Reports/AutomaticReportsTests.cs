using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Reports;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Reports;

/// <summary>Report-batches R31: on or off for a Customer, by a stored choice or by the default, which is off.</summary>
public class AutomaticReportsTests
{
    [Test]
    public void TheDefault_IsOff() => AutomaticReports.DefaultEnabled.ShouldBeFalse();

    [Test]
    public void NoChoice_IsOff() => AutomaticReports.IsOn(null).ShouldBeFalse();

    [TestCase(true)]
    [TestCase(false)]
    public void AChoice_WinsOverTheDefault(bool choice) => AutomaticReports.IsOn(choice).ShouldBe(choice);

    [Test]
    public void AChoice_IsStoredAndChanged()
    {
        var choice = CustomerAutomaticReport.Create(tenantId: 4, customerId: 55, reportId: 9, enabled: true);
        (choice.TenantId, choice.CustomerId, choice.ReportId, choice.Enabled).ShouldBe((4, 55, 9, true));

        choice.Set(false);
        choice.Enabled.ShouldBeFalse();

        choice.Set(true);
        choice.Enabled.ShouldBeTrue();
    }
}

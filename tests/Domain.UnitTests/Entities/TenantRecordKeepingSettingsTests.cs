using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-file-and-register R9, R11, R12, R13: the record keeping settings of a Tenant, the keep-until day
/// and "overdue for review".</summary>
public class TenantRecordKeepingSettingsTests
{
    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));

    [Test]
    public void ANewTenant_Keeps5Years_AndIsOverdueAfter30Days()
    {
        var settings = NewTenant().RecordKeeping;

        settings.RetentionYears.ShouldBe(5);
        settings.ReviewOverdueDays.ShouldBe(30);
        settings.ShouldBe(RecordKeepingSettings.Starting);
    }

    [TestCase(5, 1)]
    [TestCase(50, 365)]
    [TestCase(7, 90)]
    public void NumbersWithinTheirLimits_AreKept(int years, int days)
    {
        var tenant = NewTenant();

        tenant.SetRecordKeeping(RecordKeepingSettings.Create(years, days));

        tenant.RecordKeeping.RetentionYears.ShouldBe(years);
        tenant.RecordKeeping.ReviewOverdueDays.ShouldBe(days);
    }

    [TestCase(4, 30)]
    [TestCase(51, 30)]
    [TestCase(0, 30)]
    [TestCase(5, 0)]
    [TestCase(5, 366)]
    [TestCase(5, -1)]
    public void NumbersOutsideTheirLimits_AreRefused(int years, int days)
    {
        Should.Throw<DomainException>(() => RecordKeepingSettings.Create(years, days))
            .Message.ShouldBe(RecordKeepingSettings.ShapeMessage);
    }

    [Test]
    public void ASecondSetting_ReplacesTheFirst()
    {
        var tenant = NewTenant();
        tenant.SetRecordKeeping(RecordKeepingSettings.Create(10, 60));

        tenant.SetRecordKeeping(RecordKeepingSettings.Create(6, 2));

        tenant.RecordKeeping.ShouldBe(RecordKeepingSettings.Create(6, 2));
    }

    [TestCase(5, "2027-08-14", "2032-08-14")]
    [TestCase(7, "2027-08-14", "2034-08-14")]
    [TestCase(5, "2028-02-29", "2033-02-28")]
    [TestCase(8, "2028-02-29", "2036-02-29")]
    [TestCase(50, "2026-12-31", "2076-12-31")]
    public void TheKeepUntilDay_IsTheEndPlusTheYears_InCalendarYears(int years, string endedOn, string keepUntil)
    {
        RecordKeepingSettings.Create(years, 30).KeepUntil(DateOnly.Parse(endedOn)).ShouldBe(DateOnly.Parse(keepUntil));
    }

    private static readonly DateTimeOffset DueSince = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    [TestCase("2027-03-31", false)]
    [TestCase("2027-04-01", true)]
    [TestCase("2027-03-01", false)]
    [TestCase("2027-06-01", true)]
    public void ARecordDueFor30Days_IsOverdueFromTheDayAfterTheLastDay(string today, bool overdue)
    {
        RecordKeepingSettings.Starting.IsOverdue(DueSince, DateOnly.Parse(today)).ShouldBe(overdue);
    }

    [Test]
    public void TheDayOfDueSince_IsItsUtcDay()
    {
        // 1 March 23:30 at UTC-05:00 is 2 March 04:30 UTC.
        var dueSince = new DateTimeOffset(2027, 3, 1, 23, 30, 0, TimeSpan.FromHours(-5));

        RecordKeepingSettings.Create(5, 1).IsOverdue(dueSince, new DateOnly(2027, 3, 3)).ShouldBeFalse();
        RecordKeepingSettings.Create(5, 1).IsOverdue(dueSince, new DateOnly(2027, 3, 4)).ShouldBeTrue();
        RecordKeepingSettings.DueDays(dueSince, new DateOnly(2027, 3, 4)).ShouldBe(2);
    }

    [TestCase("2027-03-01", 0)]
    [TestCase("2027-03-02", 1)]
    [TestCase("2027-04-01", 31)]
    public void DueDays_AreTheDaysFromTheDayOfDueSince(string today, int days)
    {
        RecordKeepingSettings.DueDays(DueSince, DateOnly.Parse(today)).ShouldBe(days);
    }
}

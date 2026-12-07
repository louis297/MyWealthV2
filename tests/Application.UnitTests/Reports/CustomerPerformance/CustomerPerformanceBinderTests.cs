using System.Text.Json;
using MyWealthV2.Application.Reports;
using NUnit.Framework;
using Shouldly;
using MyWealthV2.Application.Reports.CustomerPerformance;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;

/// <summary>Performance-report R9, R10: the parameters, their form, and the checks by the platform's clock.</summary>
public class CustomerPerformanceBinderTests
{
    private static readonly Guid Customer = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    // The last final day is 2026-07-06.
    private static readonly DateOnly Today = new(2026, 7, 8);

    private static CustomerPerformanceBinding Bind(string json, DateOnly? today = null)
    {
        using var document = JsonDocument.Parse(json);
        return CustomerPerformanceBinder.Bind(document.RootElement, today ?? Today);
    }

    private static void ShouldRefuse(string json, string key, string message, DateOnly? today = null)
    {
        var exception = Should.Throw<ValidationException>(() => Bind(json, today));
        exception.Errors.Keys.ShouldBe([key]);
        exception.Errors[key].ShouldBe([message]);
    }

    [Test]
    public void TheCode_IsCustomerPerformance()
    {
        CustomerPerformanceBinder.Code.ShouldBe("customer-performance");
    }

    [Test]
    public void TheCustomerAlone_GivesNoDates_AndASnapshotOfTheCustomerOnly()
    {
        var binding = Bind($$"""{"customerId":"{{Customer}}"}""");

        (binding.CustomerId, binding.From, binding.To).ShouldBe((Customer, null, null));
        binding.SnapshotJson.ShouldBe($$"""{"customerId":"{{Customer}}"}""");
    }

    [Test]
    public void TwoDates_AreInTheBindingAndTheSnapshot_InTheOrderOfR9()
    {
        var binding = Bind($$"""{"to":"2026-03-31","from":"2026-01-01","customerId":"{{Customer}}"}""");

        (binding.CustomerId, binding.From, binding.To).ShouldBe((Customer, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31)));
        binding.SnapshotJson.ShouldBe($$"""{"customerId":"{{Customer}}","from":"2026-01-01","to":"2026-03-31"}""");
    }

    [Test]
    public void OneDate_IsTheOnlyDateOfTheSnapshot()
    {
        Bind($$"""{"customerId":"{{Customer}}","from":"2025-07-07"}""").SnapshotJson
            .ShouldBe($$"""{"customerId":"{{Customer}}","from":"2025-07-07"}""");
        Bind($$"""{"customerId":"{{Customer}}","to":"2026-06-30"}""").SnapshotJson
            .ShouldBe($$"""{"customerId":"{{Customer}}","to":"2026-06-30"}""");
        Bind($$"""{"customerId":"{{Customer}}","from":null}""").SnapshotJson.ShouldBe($$"""{"customerId":"{{Customer}}"}""");
    }

    [Test]
    public void NoCustomerId_IsRequired()
    {
        ShouldRefuse("""{"from":"2026-01-01"}""", "customerId", "customerId is required.");
        ShouldRefuse($$"""{"customerId":"{{Guid.Empty}}"}""", "customerId", "customerId is required.");
    }

    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","from":"2026-02-30"}""")]
    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","from":"01/01/2026"}""")]
    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","to":20260101}""")]
    [TestCase("""{"customerId":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee","to":"2026-01-01T00:00:00Z"}""")]
    [TestCase("""{"customerId":42}""")]
    [TestCase("""{"customerId":"not a uuid"}""")]
    public void AValueThatIsNotADate_OrOfAnotherType_IsNotValid(string json)
    {
        ShouldRefuse(json, "parameters", "parameters are not valid.");
    }

    [Test]
    public void AnyOtherField_IsUnknown()
    {
        ShouldRefuse($$"""{"customerId":"{{Customer}}","period":"last-month"}""", "parameters", "unknown field.");
        ShouldRefuse($$"""{"customerId":"{{Customer}}","asOf":"2026-07-01"}""", "parameters", "unknown field.");
    }

    [Test]
    public void ToAfterTheLastFinalDay_IsRefused()
    {
        Bind($$"""{"customerId":"{{Customer}}","to":"2026-07-06"}""").To.ShouldBe(new DateOnly(2026, 7, 6));
        ShouldRefuse($$"""{"customerId":"{{Customer}}","to":"2026-07-07"}""", "to",
            "to must be on or before 2026-07-06, the last day whose prices are final.");
    }

    [Test]
    public void FromAfterTheLastFinalDay_IsRefused()
    {
        Bind($$"""{"customerId":"{{Customer}}","from":"2026-07-06"}""").From.ShouldBe(new DateOnly(2026, 7, 6));
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-07-07"}""", "from",
            "from must be on or before 2026-07-06, the last day whose prices are final.");
    }

    [Test]
    public void TheLastFinalDay_IsTodayLessTwoDays_ByTheClock()
    {
        ShouldRefuse($$"""{"customerId":"{{Customer}}","to":"2026-07-06"}""", "to",
            "to must be on or before 2026-07-05, the last day whose prices are final.", new DateOnly(2026, 7, 7));
    }

    [Test]
    public void FromAfterTo_IsRefused()
    {
        Bind($$"""{"customerId":"{{Customer}}","from":"2026-03-31","to":"2026-03-31"}""").From.ShouldBe(new DateOnly(2026, 3, 31));
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2026-04-01","to":"2026-03-31"}""", "from", "from must be on or before to.");
    }

    [Test]
    public void BothDates_MoreThan3660Days_IsRefused()
    {
        // 2016-06-29 to 2026-07-06 is 3,660 days.
        Bind($$"""{"customerId":"{{Customer}}","from":"2016-06-29","to":"2026-07-06"}""").From.ShouldBe(new DateOnly(2016, 6, 29));
        ShouldRefuse($$"""{"customerId":"{{Customer}}","from":"2016-06-28","to":"2026-07-06"}""", "from", "A period covers at most 3,660 days.");
        Bind($$"""{"customerId":"{{Customer}}","from":"2000-01-01"}""").From.ShouldBe(new DateOnly(2000, 1, 1));
    }
}

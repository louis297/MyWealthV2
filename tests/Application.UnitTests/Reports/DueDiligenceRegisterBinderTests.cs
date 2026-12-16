using System.Text.Json;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Reports.DueDiligenceRegister;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Reports;

/// <summary>Due-diligence-file-and-register R34, R35, R42: the parameters of the Due Diligence Register.</summary>
public class DueDiligenceRegisterBinderTests
{
    private static readonly DateOnly Today = new(2027, 7, 1);

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static (string Key, string Message) Error(Action bind)
    {
        var exception = Should.Throw<ValidationException>(bind);
        var (key, messages) = exception.Errors.ShouldHaveSingleItem();
        return (key, messages.ShouldHaveSingleItem());
    }

    [Test]
    public void ARequestWithoutTo_StoresAnEmptySnapshot()
    {
        var binding = DueDiligenceRegisterBinder.Bind(Json("{}"), Today);

        binding.To.ShouldBeNull();
        binding.SnapshotJson.ShouldBe("{}");
    }

    [TestCase("2027-06-30")]
    [TestCase("2000-01-01")]
    [TestCase("2027-07-01")]
    public void ARequestWithADayInItsRange_StoresIt(string to)
    {
        var binding = DueDiligenceRegisterBinder.Bind(Json($$"""{"to":"{{to}}"}"""), Today);

        binding.To.ShouldBe(DateOnly.Parse(to));
        binding.SnapshotJson.ShouldBe($$"""{"to":"{{to}}"}""");
    }

    [TestCase("1999-12-31")]
    [TestCase("2027-07-02")]
    [TestCase("2027-02-30")]
    [TestCase("30/06/2027")]
    [TestCase("")]
    public void ARequestWithAToThatIsNoDayInItsRange_IsRefusedAtTo(string to)
    {
        Error(() => DueDiligenceRegisterBinder.Bind(Json($$"""{"to":"{{to}}"}"""), Today))
            .ShouldBe(("to", DueDiligenceRegisterBinder.ToMessage));
    }

    [TestCase("""{"to":20270630}""")]
    [TestCase("""{"to":true}""")]
    [TestCase("""{"from":"2026-07-01"}""")]
    [TestCase("""{"period":"LastYear"}""")]
    [TestCase("""{"tenantId":"6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88"}""")]
    [TestCase("""{"to":"2027-06-30","other":1}""")]
    [TestCase("[]")]
    [TestCase("\"2027-06-30\"")]
    public void ARequestOfAnotherShape_IsRefusedAtParameters(string json)
    {
        Error(() => DueDiligenceRegisterBinder.Bind(Json(json), Today))
            .ShouldBe(("parameters", DueDiligenceRegisterBinder.ParametersMessage));
    }

    [Test]
    public void ASchedule_TakesAnEmptyObject()
    {
        DueDiligenceRegisterBinder.BindSchedule(Json("{}")).ShouldBe("{}");
    }

    [Test]
    public void AScheduleWithTo_IsRefusedAtTo()
    {
        Error(() => DueDiligenceRegisterBinder.BindSchedule(Json("""{"to":"2027-06-30"}""")))
            .ShouldBe(("to", DueDiligenceRegisterBinder.ScheduleToMessage));
    }

    [TestCase("""{"period":"LastYear"}""")]
    [TestCase("""{"from":"2026-07-01"}""")]
    [TestCase("[]")]
    public void AScheduleOfAnotherShape_IsRefusedAtParameters(string json)
    {
        Error(() => DueDiligenceRegisterBinder.BindSchedule(Json(json)))
            .ShouldBe(("parameters", DueDiligenceRegisterBinder.ParametersMessage));
    }

    [Test]
    public void ASnapshot_IsBoundWithoutTheClock()
    {
        DueDiligenceRegisterBinder.BindSnapshot(Json("{}")).To.ShouldBeNull();
        DueDiligenceRegisterBinder.BindSnapshot(Json("""{"to":"2027-06-30"}""")).To.ShouldBe(new DateOnly(2027, 6, 30));
    }
}

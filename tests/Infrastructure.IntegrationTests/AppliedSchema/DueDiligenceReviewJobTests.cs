using System.Text.Json;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Infrastructure.DueDiligence;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Due-diligence-review R20: the recurring job <c>due-diligence-review</c>.</summary>
public class DueDiligenceReviewJobTests
{
    [Test]
    public void TheJob_IsRegisteredOnce_DailyAt1600Utc_OnQueueDueDiligence_WithNoAutomaticRetry()
    {
        using var host = HangfireHost();
        var recurring = host.Services.GetRequiredService<IRecurringJobManager>();

        DueDiligenceReviewRecurringJob.Register(recurring);
        DueDiligenceReviewRecurringJob.Register(recurring);

        using var storage = host.Services.GetRequiredService<JobStorage>().GetConnection();
        storage.GetAllItemsFromSet("recurring-jobs").ShouldBe(["due-diligence-review"]);
        var job = storage.GetAllEntriesFromHash("recurring-job:due-diligence-review");
        job["Cron"].ShouldBe("0 16 * * *");
        job["TimeZoneId"].ShouldBe("UTC");
        using var payload = JsonDocument.Parse(job["Job"]);
        payload.RootElement.GetProperty("Queue").GetString().ShouldBe("due-diligence");
        payload.RootElement.GetProperty("Type").GetString()!.ShouldContain("DueDiligenceReviewJob");
        typeof(DueDiligenceReviewJob).GetMethod(nameof(DueDiligenceReviewJob.Run))!
            .GetCustomAttributesData()
            .Single(data => data.AttributeType == typeof(AutomaticRetryAttribute))
            .NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    [Test]
    public void TheWorker_ListensOnTheQueue()
    {
        DueDiligenceReviewRecurringJob.Queue.ShouldBe("due-diligence");
        DueDiligenceReviewJob.JobId.ShouldBe("due-diligence-review");
    }

    private static IHost HangfireHost()
    {
        var builder = TestHost.CreateBuilder();
        builder.Services.AddHangfire(configuration => configuration.UseInMemoryStorage());
        return builder.Build();
    }
}

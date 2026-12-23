using System.Text.Json;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Infrastructure.AdviceReviews;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Advice-review R23: the recurring job <c>advice-review</c>.</summary>
public class AdviceReviewJobTests
{
    [Test]
    public void TheJob_IsRegisteredOnce_DailyAt1630Utc_OnQueueAdvice_WithNoAutomaticRetry()
    {
        using var host = HangfireHost();
        var recurring = host.Services.GetRequiredService<IRecurringJobManager>();

        AdviceReviewRecurringJob.Register(recurring);
        AdviceReviewRecurringJob.Register(recurring);

        using var storage = host.Services.GetRequiredService<JobStorage>().GetConnection();
        storage.GetAllItemsFromSet("recurring-jobs").ShouldBe(["advice-review"]);
        var job = storage.GetAllEntriesFromHash("recurring-job:advice-review");
        job["Cron"].ShouldBe("30 16 * * *");
        job["TimeZoneId"].ShouldBe("UTC");
        using var payload = JsonDocument.Parse(job["Job"]);
        payload.RootElement.GetProperty("Queue").GetString().ShouldBe("advice");
        payload.RootElement.GetProperty("Type").GetString()!.ShouldContain("AdviceReviewJob");
        typeof(AdviceReviewJob).GetMethod(nameof(AdviceReviewJob.Run))!
            .GetCustomAttributesData()
            .Where(data => data.AttributeType == typeof(AutomaticRetryAttribute)).ShouldHaveSingleItem()
            .NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    [Test]
    public void TheWorker_ListensOnTheQueue()
    {
        AdviceReviewRecurringJob.Queue.ShouldBe("advice");
        AdviceReviewJob.JobId.ShouldBe("advice-review");
    }

    private static IHost HangfireHost()
    {
        var builder = TestHost.CreateBuilder();
        builder.Services.AddHangfire(configuration => configuration.UseInMemoryStorage());
        return builder.Build();
    }
}

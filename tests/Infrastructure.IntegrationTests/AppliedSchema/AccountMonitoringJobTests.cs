using System.Text.Json;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyWealthV2.Infrastructure.AccountMonitoring;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Account-monitoring R18: the recurring job <c>account-monitoring</c>.</summary>
public class AccountMonitoringJobTests
{
    [Test]
    public void TheJob_IsRegisteredOnce_Every15MinutesUtc_OnQueueDueDiligence_WithNoAutomaticRetry()
    {
        using var host = HangfireHost();
        var recurring = host.Services.GetRequiredService<IRecurringJobManager>();

        AccountMonitoringRecurringJob.Register(recurring);
        AccountMonitoringRecurringJob.Register(recurring);

        using var storage = host.Services.GetRequiredService<JobStorage>().GetConnection();
        storage.GetAllItemsFromSet("recurring-jobs").ShouldBe(["account-monitoring"]);
        var job = storage.GetAllEntriesFromHash("recurring-job:account-monitoring");
        job["Cron"].ShouldBe("*/15 * * * *");
        job["TimeZoneId"].ShouldBe("UTC");
        using var payload = JsonDocument.Parse(job["Job"]);
        payload.RootElement.GetProperty("Queue").GetString().ShouldBe("due-diligence");
        payload.RootElement.GetProperty("Type").GetString()!.ShouldContain("AccountMonitoringJob");
        typeof(AccountMonitoringJob).GetMethod(nameof(AccountMonitoringJob.Run))!
            .GetCustomAttributesData()
            .Single(data => data.AttributeType == typeof(AutomaticRetryAttribute))
            .NamedArguments.Single(argument => argument.MemberName == nameof(AutomaticRetryAttribute.Attempts))
            .TypedValue.Value.ShouldBe(0);
    }

    [Test]
    public void TheWorker_ListensOnTheQueue()
    {
        AccountMonitoringRecurringJob.Queue.ShouldBe("due-diligence");
        AccountMonitoringJob.JobId.ShouldBe("account-monitoring");
    }

    private static IHost HangfireHost()
    {
        var builder = TestHost.CreateBuilder();
        builder.Services.AddHangfire(configuration => configuration.UseInMemoryStorage());
        return builder.Build();
    }
}

using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Reports;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>
/// A <see cref="ReportJob"/> whose report request sides and generators read a fixed clock, so that a test can say on
/// which day a schedule runs and when its execution is generated (report-schedule-period R5, R21, R22). The rest of the
/// job comes from <paramref name="services"/> as it does for the real job.
/// </summary>
internal static class FixedClockReportJob
{
    public static ReportJob Create(IServiceProvider services, DateTimeOffset utcNow)
    {
        var clock = new FixedClock(utcNow);
        var requests = services.GetServices<IReportRequests>()
            .Select(item => (IReportRequests)WithClock(services, item.GetType(), clock))
            .ToList();
        var generators = services.GetServices<IReportGenerator>()
            .Select(item => (IReportGenerator)WithClock(services, item.GetType(), clock))
            .ToList();
        object[] arguments =
        [
            (IReportRequestsRegistry)new ReportRequestsRegistry(requests),
            (IReportGeneratorRegistry)new ReportGeneratorRegistry(generators)
        ];
        return ActivatorUtilities.CreateInstance<ReportJob>(
            services, TakesClock(typeof(ReportJob)) ? [.. arguments, (TimeProvider)clock] : arguments);
    }

    /// <summary>Runs the scheduled job of <paramref name="scheduleId"/> on the moment <paramref name="utcNow"/>.</summary>
    public static async Task RunScheduledAsync(Guid scheduleId, DateTimeOffset utcNow)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await Create(scope.ServiceProvider, utcNow).RunScheduled(scheduleId);
    }

    /// <summary>Generates the execution <paramref name="executionId"/> on the moment <paramref name="utcNow"/>.</summary>
    public static async Task ExecuteAsync(Guid executionId, DateTimeOffset utcNow)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await Create(scope.ServiceProvider, utcNow).Execute(executionId);
    }

    private static object WithClock(IServiceProvider services, Type type, TimeProvider clock) =>
        TakesClock(type)
            ? ActivatorUtilities.CreateInstance(services, type, clock)
            : ActivatorUtilities.CreateInstance(services, type);

    private static bool TakesClock(Type type) =>
        type.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .Any(constructor => constructor.GetParameters().Any(parameter => parameter.ParameterType == typeof(TimeProvider)));

    private sealed class FixedClock(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

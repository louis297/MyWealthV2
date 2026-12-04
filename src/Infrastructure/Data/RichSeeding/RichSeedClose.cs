using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdvisoryFees.Runs;
using MyWealthV2.Application.Interest.Runs;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R26, R30: the demo TenantAdmin closes the period, then the SystemAdmin of rich-seed-outside-development
/// R10 starts a valuation run, an interest run and an advisory fee run, each of which runs at once. The close does not
/// hold back the runs: the valuation run reads the close date only for External accounts, and the other two do not
/// read it.
/// </summary>
public static class RichSeedClose
{
    public const string Note = "Rich seed";

    /// <summary>R26: the last 31 March that is at least two days before the run day.</summary>
    public static DateOnly CloseThrough(DateOnly runDay)
    {
        var latest = runDay.AddDays(-2);
        var march = new DateOnly(latest.Year, 3, 31);
        return march <= latest ? march : march.AddYears(-1);
    }

    public static async Task RunAsync(
        IServiceProvider services, SeedWindow window, RichSeedPeopleDirectory directory, CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        Guid tenant;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            tenant = await db.Tenants.AsNoTracking()
                .Where(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                .Select(row => row.PublicId)
                .SingleAsync(cancellationToken);
        }

        var closeThrough = CloseThrough(window.RunDay);
        await actor.SendAsync(directory[DevelopmentIdentitySeeder.TenantAdminEmail], new ChangeCloseDateCommand
        {
            ClosedThrough = JsonSerializer.SerializeToElement(Date(closeThrough)),
            Note = Note
        }, cancellationToken);

        var systemAdmin = await SystemAdminAsync(services, cancellationToken);
        var lastFinalDay = Date(ValuationRules.LastFinalDay(window.RunDay));
        await actor.SendAsync(systemAdmin, new StartValuationRunCommand { TenantId = tenant, ThroughDate = lastFinalDay }, cancellationToken);
        await actor.SendAsync(systemAdmin, new StartInterestRunCommand { TenantId = tenant, AsOfDate = window.To }, cancellationToken);
        await actor.SendAsync(systemAdmin, new StartAdvisoryFeeRunCommand { TenantId = tenant, ThroughDate = lastFinalDay }, cancellationToken);
    }

    /// <summary>
    /// Rich-seed-outside-development R10: the runs are started as the Active SystemAdmin who was created first. In
    /// Development that is <c>system-admin@localhost</c>; on the VPS the bootstrap SystemAdmin.
    /// </summary>
    public static async Task<Guid> SystemAdminAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.AsNoTracking()
            .Where(person => person.Role == UserRole.SystemAdmin && person.Status == UserStatus.Active)
            .OrderBy(person => person.Created)
            .ThenBy(person => person.Id)
            .Select(person => person.PublicId)
            .FirstAsync(cancellationToken);
    }

    private static string Date(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

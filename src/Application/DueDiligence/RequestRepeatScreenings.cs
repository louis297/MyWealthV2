namespace MyWealthV2.Application.DueDiligence;

/// <summary>R22: what a run of the repeat did: the screenings it wrote and the Tenants it could not finish.</summary>
public sealed record ScreeningRepeatOutcome(int Written, int FailedTenants);

/// <summary>
/// Due-diligence-screening R13, R22: the job <c>screening-repeat</c>. It reads local tables only and calls no provider:
/// for each Tenant that repeats, one after another, it writes the <c>Pending</c> screenings that are due, each record in
/// a transaction of its own; the job of R17 sends them.
/// </summary>
public class RequestRepeatScreenings
{
    public Task<ScreeningRepeatOutcome> RunAsync(CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}

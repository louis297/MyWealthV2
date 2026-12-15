using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R18, R19: what a run of the send step did. <see cref="Stopped"/>: it left checks for the next run after
/// three outages in a row.</summary>
public sealed record IdentityCheckSendOutcome(int Answered, int Failed, bool Stopped);

/// <summary>
/// Due-diligence-identity-checks R18 to R22: the send step of <c>identity-check-sync:{connection}</c>. It sends every
/// <c>Pending</c> check of the connection, oldest first, at most 200 in a run: it records the attempt and commits,
/// calls the port, and stores the answer in one transaction before it is used (ADR 0021 rule 7). It logs ids and
/// failure kinds only (R46).
/// </summary>
public class SendIdentityChecks(
    IApplicationDbContext db,
    IIdentityChecks checks,
    TimeProvider time,
    ILogger<SendIdentityChecks> logger)
{
    public const int MaxPerRun = 200;

    /// <summary>R19: the sends in a row that fail as an outage before a run spares the provider.</summary>
    public const int OutagesToStop = 3;

    public Task<IdentityCheckSendOutcome> RunAsync(string connection, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException($"{db}{checks}{time}{logger}");
}

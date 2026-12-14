namespace MyWealthV2.Application.DueDiligence;

/// <summary>R18, R19: what a run of the send step did.</summary>
public sealed record ScreeningSendOutcome(int Answered, int Failed, bool Stopped);

/// <summary>
/// Due-diligence-screening R18 to R21, R23: the send step of <c>screening-sync:{connection}</c>. It sends every
/// <c>Pending</c> screening of the connection, oldest first, at most 200 in a run, and stores each answer before it is
/// used.
/// </summary>
public class SendScreenings
{
    public const int MaxPerRun = 200;

    public Task<ScreeningSendOutcome> RunAsync(string connection, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}

using System.Collections.Concurrent;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>
/// The functional host's screening provider (due-diligence-screening §9.1; ADR 0021 rule 19). It answers every check
/// with no hit unless a test scripted an answer or a failure for the family name it is sent, and records what it was
/// sent. Reset before each test.
/// </summary>
internal sealed class InMemoryScreeningChecks : IScreeningChecks
{
    private readonly ConcurrentDictionary<string, Queue<ScreeningCheckResult>> _scripted = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<(string Connection, ScreeningCheck Check)> _requests = new();
    private int _next;

    public IReadOnlyList<(string Connection, ScreeningCheck Check)> Requests => _requests.ToList();

    /// <summary>A failure for every check, when set.</summary>
    public ScreeningFailure? Failure { get; set; }

    public void Reset()
    {
        _scripted.Clear();
        _requests.Clear();
        Failure = null;
    }

    /// <summary>The next check of <paramref name="familyName"/> gets <paramref name="result"/>; later ones the next
    /// scripted result, or no hit.</summary>
    public void Script(string familyName, ScreeningCheckResult result)
    {
        var queue = _scripted.GetOrAdd(familyName, _ => new Queue<ScreeningCheckResult>());
        lock (queue)
        {
            queue.Enqueue(result);
        }
    }

    /// <summary>An answer of the provider with <paramref name="hits"/>.</summary>
    public ScreeningCheckResult Answer(params ScreeningAnswerHit[] hits) =>
        ScreeningCheckResult.Answered(new ScreeningAnswer($"fake-SC{Interlocked.Increment(ref _next)}", hits, false));

    public Task<ScreeningCheckResult> ScreenAsync(string connection, ScreeningCheck check, CancellationToken cancellationToken)
    {
        _requests.Enqueue((connection, check));
        if (Failure is { } failure)
        {
            return Task.FromResult(ScreeningCheckResult.Failed(failure));
        }

        if (_scripted.TryGetValue(check.FamilyName, out var queue))
        {
            lock (queue)
            {
                if (queue.Count > 0)
                {
                    return Task.FromResult(queue.Dequeue());
                }
            }
        }

        return Task.FromResult(Answer());
    }
}

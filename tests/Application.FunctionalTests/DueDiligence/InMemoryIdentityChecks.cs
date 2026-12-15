using System.Collections.Concurrent;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>
/// The functional host's identity check provider (due-diligence-identity-checks §9.1; ADR 0021 rule 19). It answers
/// every check with no result unless a test scripted an answer or a failure for the family name it is sent, and records
/// what it was sent. Reset before each test.
/// </summary>
internal sealed class InMemoryIdentityChecks : IIdentityChecks
{
    private readonly ConcurrentDictionary<string, Queue<IdentityCheckCallResult>> _scripted = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<(string Connection, IdentityCheckQuestion Check)> _requests = new();
    private int _next;

    public IReadOnlyList<(string Connection, IdentityCheckQuestion Check)> Requests => _requests.ToList();

    /// <summary>A failure for every check, when set.</summary>
    public IdentityCheckFailure? Failure { get; set; }

    /// <summary>Runs while a check is with the provider, before it answers, when set.</summary>
    public Func<IdentityCheckQuestion, Task>? WhileChecking { get; set; }

    public void Reset()
    {
        _scripted.Clear();
        _requests.Clear();
        Failure = null;
        WhileChecking = null;
    }

    /// <summary>The next check of <paramref name="familyName"/> gets <paramref name="result"/>; later ones the next
    /// scripted result, or no result.</summary>
    public void Script(string familyName, IdentityCheckCallResult result)
    {
        var queue = _scripted.GetOrAdd(familyName, _ => new Queue<IdentityCheckCallResult>());
        lock (queue)
        {
            queue.Enqueue(result);
        }
    }

    /// <summary>An answer of the provider with <paramref name="results"/>.</summary>
    public IdentityCheckCallResult Answer(params IdentityCheckAnswerResult[] results) =>
        IdentityCheckCallResult.Answered(new IdentityCheckAnswer($"fake-IC{Interlocked.Increment(ref _next)}", results));

    public async Task<IdentityCheckCallResult> CheckAsync(string connection, IdentityCheckQuestion check, CancellationToken cancellationToken)
    {
        _requests.Enqueue((connection, check));
        if (WhileChecking is { } whileChecking)
        {
            await whileChecking(check);
        }

        if (Failure is { } failure)
        {
            return IdentityCheckCallResult.Failed(failure);
        }

        if (_scripted.TryGetValue(check.FamilyName, out var queue))
        {
            lock (queue)
            {
                if (queue.Count > 0)
                {
                    return queue.Dequeue();
                }
            }
        }

        return Answer();
    }
}

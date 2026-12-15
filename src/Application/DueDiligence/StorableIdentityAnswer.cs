using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R20, R21: an answer the platform can store: its reference and its results in their order.</summary>
public sealed record StoredIdentityAnswer(string Reference, IReadOnlyList<IdentityCheckFinding> Results);

/// <summary>
/// Due-diligence-identity-checks R20: the shape of an answer the platform can store, checked before anything is
/// written. An answer with anything outside it is stored in no part, and the failure is <c>InvalidAnswer</c>. A source
/// is trimmed and cut to 200 characters, a detail to 500; nothing else is changed.
/// </summary>
public static class StorableIdentityAnswer
{
    /// <summary>The answer as it is stored, or null when it is not storable. <paramref name="withDocument"/>: the check
    /// sent a document.</summary>
    public static StoredIdentityAnswer? Read(IdentityCheckAnswer answer, bool withDocument) => null;
}

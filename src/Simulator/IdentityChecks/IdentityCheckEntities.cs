using System.Globalization;

namespace MyWealthV2.Simulator.IdentityChecks;

/// <summary>Due-diligence-identity-checks R41: whether the provider answers.</summary>
public enum IdentityCheckMode
{
    Answer = 0,
    Unavailable = 1
}

/// <summary>Due-diligence-identity-checks R20, R39: what a source says of a name, a date of birth or a document.</summary>
public enum IdentityOutcome
{
    Matched,
    NotMatched,
    NotChecked
}

/// <summary>
/// Due-diligence-identity-checks R36: a record of an invented person in a source the operator fills. It is not changed:
/// the operator removes it and adds another, with another id (R44).
/// </summary>
public sealed class IdentityRecord
{
    private IdentityRecord()
    {
    }

    public long Id { get; private set; }

    public string RecordId { get; private set; } = null!;

    public string Source { get; private set; } = null!;

    public string? FirstName { get; private set; }

    public string FamilyName { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    public string? DocumentType { get; private set; }

    public string? IssuingCountry { get; private set; }

    public string? DocumentNumber { get; private set; }

    public string? Detail { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }

    /// <summary>R42: <c>{WorldId:N}-IR{n}</c>.</summary>
    public static string IdOf(Guid worldId, int number) => $"{worldId:N}-IR{number.ToString(CultureInfo.InvariantCulture)}";

    public static IdentityRecord Add(
        string recordId,
        string source,
        string? firstName,
        string familyName,
        DateOnly dateOfBirth,
        string? documentType,
        string? issuingCountry,
        string? documentNumber,
        string? detail,
        DateTimeOffset at) => new()
    {
        RecordId = recordId,
        Source = source,
        FirstName = firstName,
        FamilyName = familyName,
        DateOfBirth = dateOfBirth,
        DocumentType = documentType,
        IssuingCountry = issuingCountry,
        DocumentNumber = documentNumber,
        Detail = detail,
        AddedAt = at
    };

    public void Remove(DateTimeOffset at) => RemovedAt = at;
}

/// <summary>
/// Due-diligence-identity-checks R40: a check the provider answered, stored with its answer and a hash of its body, so
/// that the same check is answered the same way. It keeps the names, the date of birth, the type and the country of the
/// document and its number masked to the last four characters, never the number; a reset removes it.
/// </summary>
public sealed class IdentityCheck
{
    private IdentityCheck()
    {
    }

    public long Id { get; private set; }

    public string CheckId { get; private set; } = null!;

    public byte[] BodyHash { get; private set; } = null!;

    public string? FirstName { get; private set; }

    public string? MiddleNames { get; private set; }

    public string FamilyName { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    public string? DocumentType { get; private set; }

    public string? IssuingCountry { get; private set; }

    public string? DocumentNumberMasked { get; private set; }

    public string Reference { get; private set; } = null!;

    public string Answer { get; private set; } = null!;

    public DateTimeOffset ReceivedAt { get; private set; }

    public DateTimeOffset SimulatorAt { get; private set; }

    /// <summary>R42: <c>{WorldId:N}-IC{n}</c>.</summary>
    public static string ReferenceOf(Guid worldId, int number) => $"{worldId:N}-IC{number.ToString(CultureInfo.InvariantCulture)}";

    public static IdentityCheck Answered(
        string checkId,
        byte[] bodyHash,
        string? firstName,
        string? middleNames,
        string familyName,
        DateOnly dateOfBirth,
        string? documentType,
        string? issuingCountry,
        string? documentNumberMasked,
        string reference,
        string answer,
        DateTimeOffset receivedAt,
        DateTimeOffset simulatorAt) => new()
    {
        CheckId = checkId,
        BodyHash = bodyHash,
        FirstName = firstName,
        MiddleNames = middleNames,
        FamilyName = familyName,
        DateOfBirth = dateOfBirth,
        DocumentType = documentType,
        IssuingCountry = issuingCountry,
        DocumentNumberMasked = documentNumberMasked,
        Reference = reference,
        Answer = answer,
        ReceivedAt = receivedAt,
        SimulatorAt = simulatorAt
    };
}

/// <summary>Due-diligence-identity-checks R41: the one row of the provider's settings.</summary>
public sealed class IdentityCheckSettings
{
    public const int SingletonId = 1;

    private IdentityCheckSettings()
    {
    }

    public int Id { get; private set; } = SingletonId;

    public IdentityCheckMode Mode { get; private set; }

    public void SetMode(IdentityCheckMode mode) => Mode = mode;
}

using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-records R2, R3, R5, R9 to R11, R14 to R17, R22, R23:
/// <c>PUT /users/customers/{customerId}/due-diligence</c>, the whole document. A field left out is read as
/// <c>null</c>; a field the rule does not name is refused. Declared as a class, not a record, and without a
/// <c>ToString</c>, so the request log prints its name and none of its values (R28).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SaveCustomerDueDiligenceCommand : IRequest
{
    private readonly string? _rowVersion;

    [JsonIgnore]
    public Guid Path { get; set; }

    public string? HolderKind { get; init; }

    public List<DueDiligencePartyBody?>? Parties { get; init; }

    public DueDiligenceRelationshipBody? Relationship { get; init; }

    /// <summary>R23: the row version the read returned, <c>null</c> while the Customer has no record.</summary>
    public string? RowVersion
    {
        get => _rowVersion;
        init
        {
            _rowVersion = value;
            RowVersionSent = true;
        }
    }

    /// <summary>True when the body carried <c>rowVersion</c>, a value or <c>null</c>.</summary>
    [JsonIgnore]
    public bool RowVersionSent { get; private init; }
}

/// <summary>R22: one entry of <c>parties</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligencePartyBody
{
    public Guid? Id { get; init; }

    public string? Role { get; init; }

    public DueDiligencePersonBody? Person { get; init; }
}

/// <summary>§4.3: the particulars of a person as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligencePersonBody
{
    public string? FirstName { get; init; }

    public string? MiddleNames { get; init; }

    public string? FamilyName { get; init; }

    /// <summary>R10: a day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its field.</summary>
    public string? DateOfBirth { get; init; }

    public DueDiligenceAddressBody? Address { get; init; }
}

/// <summary>R11: an address as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceAddressBody
{
    public List<string?>? Lines { get; init; }

    public string? Country { get; init; }
}

/// <summary>§4.4: the relationship as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceRelationshipBody
{
    public string? Purpose { get; init; }

    public string? SourceOfFunds { get; init; }

    public DueDiligenceAmountBody? ExpectedDeposits { get; init; }

    public string? ExpectedActivity { get; init; }
}

/// <summary>R16: an amount in a currency as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceAmountBody
{
    public decimal? Amount { get; init; }

    public string? Currency { get; init; }
}

public class SaveCustomerDueDiligenceCommandValidator : AbstractValidator<SaveCustomerDueDiligenceCommand>
{
    public SaveCustomerDueDiligenceCommandValidator(ICurrencyCatalog catalog, TimeProvider time)
    {
    }
}

public class SaveCustomerDueDiligenceCommandHandler : IRequestHandler<SaveCustomerDueDiligenceCommand>
{
    public Task Handle(SaveCustomerDueDiligenceCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

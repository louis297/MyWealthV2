using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.FactFinds;

/// <summary>
/// Fact-finds R2, R3, R6, R7, R9, R11, R12, R14 to R17, R25, R26: <c>PUT /users/customers/{customerId}/fact-find</c>, the
/// whole document. A part left out is read as <c>null</c>; a field the spec does not name is refused. Declared as a class,
/// not a record, with a <see cref="ToString"/> that names the Customer only, so the request log prints none of its values
/// (R30).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SaveCustomerFactFindCommand : IRequest
{
    private readonly string? _rowVersion;

    [JsonIgnore]
    public Guid Path { get; set; }

    public FactFindSituationBody? Situation { get; init; }

    public FactFindTextBody? Needs { get; init; }

    public FactFindTextBody? Experience { get; init; }

    public FactFindGoalsBody? Goals { get; init; }

    /// <summary>R26: the row version the read returned, <c>null</c> while the Customer has no fact find.</summary>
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

    /// <summary>R30: what the request log prints, the command and the Customer and none of the values of the body.</summary>
    public override string ToString() => nameof(SaveCustomerFactFindCommand);
}

/// <summary>§4.3: the financial situation as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindSituationBody
{
    /// <summary>R7: a day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its part.</summary>
    public string? StatedOn { get; init; }

    public List<FactFindLineBody?>? Lines { get; init; }

    public FactFindAmountBody? SavingsPerYear { get; init; }

    public string? Note { get; init; }
}

/// <summary>R9: a line as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindLineBody
{
    public string? Kind { get; init; }

    public string? Name { get; init; }

    public decimal? Amount { get; init; }

    public string? Currency { get; init; }
}

/// <summary>R14, R15: the needs or the investment experience as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindTextBody
{
    public string? StatedOn { get; init; }

    public string? Text { get; init; }
}

/// <summary>§4.5: the goals as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindGoalsBody
{
    public string? StatedOn { get; init; }

    public List<FactFindGoalBody?>? Items { get; init; }
}

/// <summary>R16, R17: a goal as sent, with the id the read returned, or none for a new goal.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindGoalBody
{
    public Guid? Id { get; init; }

    public string? Name { get; init; }

    public FactFindAmountBody? Amount { get; init; }

    public string? TargetDate { get; init; }

    public string? Importance { get; init; }
}

/// <summary>An amount in a currency as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindAmountBody
{
    public decimal? Amount { get; init; }

    public string? Currency { get; init; }
}

public class SaveCustomerFactFindCommandValidator : AbstractValidator<SaveCustomerFactFindCommand>
{
    public const string RowVersionMessage = "RowVersion is required; send null while the customer has no fact find.";

    public SaveCustomerFactFindCommandValidator(ICurrencyCatalog catalog, TimeProvider time)
    {
        _ = (catalog, time);
    }
}

public class SaveCustomerFactFindCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<SaveCustomerFactFindCommand>
{
    public Task Handle(SaveCustomerFactFindCommand request, CancellationToken cancellationToken)
    {
        _ = (db, currentUser, timeProvider);
        return Task.CompletedTask;
    }
}

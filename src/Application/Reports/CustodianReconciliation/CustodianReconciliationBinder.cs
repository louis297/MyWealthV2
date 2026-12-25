using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The parameters of report <c>custodian-reconciliation</c> (docs/features/custodian-reconciliation-report.md R3–R5): a
/// safekeeping account, or a fund safekeeping account (managed-funds R33), and, on a request, an optional run; and their scope
/// check.
/// </summary>
public static class CustodianReconciliationBinder
{
    public const string Code = "custodian-reconciliation";

    public const string NoRunMessage = "No custodian reconciliation has been run for this account.";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    /// <summary>R3: the parameters of a request, or a stored snapshot.</summary>
    public static CustodianReconciliationBinding Bind(JsonElement parameters)
    {
        CustodianReconciliationInput input;
        try
        {
            input = parameters.Deserialize<CustodianReconciliationInput>(Options) ?? throw Invalid();
        }
        catch (JsonException)
        {
            throw Invalid();
        }

        var safekeepingAccountId = input.SafekeepingAccountId == Guid.Empty ? null : input.SafekeepingAccountId;
        var fundSafekeepingAccountId = input.FundSafekeepingAccountId == Guid.Empty ? null : input.FundSafekeepingAccountId;
        if (safekeepingAccountId is not null && fundSafekeepingAccountId is not null)
        {
            throw new ValidationException([
                new ValidationFailure("fundSafekeepingAccountId", PoolRecords.NotBothSafekeeping)
            ]);
        }

        if (safekeepingAccountId is null && fundSafekeepingAccountId is null)
        {
            throw new ValidationException([
                new ValidationFailure("safekeepingAccountId", "safekeepingAccountId is required.")
            ]);
        }

        var reconciliationId = input.ReconciliationId == Guid.Empty ? null : input.ReconciliationId;
        var snapshot = JsonSerializer.Serialize(new CustodianReconciliationInput(safekeepingAccountId, fundSafekeepingAccountId, reconciliationId), Options);
        return new CustodianReconciliationBinding(safekeepingAccountId, fundSafekeepingAccountId, reconciliationId, snapshot);
    }

    /// <summary>R5: the parameters of a schedule, which prints the newest run and names none.</summary>
    public static CustodianReconciliationBinding BindSchedule(JsonElement parameters)
    {
        var binding = Bind(parameters);
        if (binding.ReconciliationId is not null)
        {
            throw new ValidationException([
                new ValidationFailure("reconciliationId", "A schedule prints the newest run and takes no reconciliationId.")
            ]);
        }

        return binding;
    }

    /// <summary>
    /// R4: the safekeeping account is the Tenant's and of the kind of its parameter, active or not, and the run, when named, is one of it; else 404.
    /// </summary>
    public static async Task<SafekeepingAccount> EnsureScopeAsync(
        IApplicationDbContext db,
        int tenantId,
        CustodianReconciliationBinding binding,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(binding);
        var account = await db.SafekeepingAccounts.IgnoreQueryFilters().AsNoTracking().Named(binding.SafekeepingAccountId, binding.FundSafekeepingAccountId)
                          .SingleOrDefaultAsync(row => row.TenantId == tenantId, cancellationToken)
                      ?? throw (binding.FundSafekeepingAccountId is { } ofFund
                          ? new NotFoundException("Fund safekeeping account", ofFund)
                          : new NotFoundException("Safekeeping account", binding.SafekeepingAccountId!.Value));
        if (binding.ReconciliationId is Guid runId
            && !await db.CustodianReconciliations.IgnoreQueryFilters().AsNoTracking().AnyAsync(
                row => row.PublicId == runId && row.TenantId == tenantId && row.SafekeepingAccountId == account.Id,
                cancellationToken))
        {
            throw new NotFoundException("Custodian reconciliation", runId);
        }

        return account;
    }

    private static ValidationException Invalid() => new([
        new ValidationFailure("parameters", "parameters are not valid.")
    ]);

    private sealed record CustodianReconciliationInput(
        [property: JsonPropertyName("safekeepingAccountId")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? SafekeepingAccountId,
        [property: JsonPropertyName("fundSafekeepingAccountId")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? FundSafekeepingAccountId,
        [property: JsonPropertyName("reconciliationId")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? ReconciliationId);
}

/// <summary>The bound parameters of the report, with exactly one of the two accounts, and the snapshot an execution stores.</summary>
public sealed record CustodianReconciliationBinding(
    Guid? SafekeepingAccountId, Guid? FundSafekeepingAccountId, Guid? ReconciliationId, string SnapshotJson)
{
    /// <summary>The parameter that names the account, for an error about it.</summary>
    public string AccountField => FundSafekeepingAccountId is null ? "safekeepingAccountId" : "fundSafekeepingAccountId";
}

using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.CustodianReconciliation;

/// <summary>
/// The parameters of report <c>custodian-reconciliation</c> (docs/features/custodian-reconciliation-report.md R3–R5): a
/// safekeeping account and, on a request, an optional run; and their scope check.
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

        if (input.SafekeepingAccountId is not Guid safekeepingAccountId || safekeepingAccountId == Guid.Empty)
        {
            throw new ValidationException([
                new ValidationFailure("safekeepingAccountId", "safekeepingAccountId is required.")
            ]);
        }

        var reconciliationId = input.ReconciliationId == Guid.Empty ? null : input.ReconciliationId;
        var snapshot = JsonSerializer.Serialize(new CustodianReconciliationInput(safekeepingAccountId, reconciliationId), Options);
        return new CustodianReconciliationBinding(safekeepingAccountId, reconciliationId, snapshot);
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
    /// R4: the safekeeping account is the Tenant's, active or not, and the run, when named, is one of it; else 404.
    /// </summary>
    public static async Task<SafekeepingAccount> EnsureScopeAsync(
        IApplicationDbContext db,
        int tenantId,
        CustodianReconciliationBinding binding,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(binding);
        var account = await db.SafekeepingAccounts.IgnoreQueryFilters().AsNoTracking()
                          .SingleOrDefaultAsync(
                              row => row.PublicId == binding.SafekeepingAccountId && row.TenantId == tenantId,
                              cancellationToken)
                      ?? throw new NotFoundException("Safekeeping account", binding.SafekeepingAccountId);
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
        [property: JsonPropertyName("safekeepingAccountId")] Guid? SafekeepingAccountId,
        [property: JsonPropertyName("reconciliationId")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? ReconciliationId);
}

/// <summary>The bound parameters of the report and the snapshot an execution stores.</summary>
public sealed record CustodianReconciliationBinding(Guid SafekeepingAccountId, Guid? ReconciliationId, string SnapshotJson);

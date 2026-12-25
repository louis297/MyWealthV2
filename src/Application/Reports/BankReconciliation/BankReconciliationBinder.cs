using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.BankReconciliation;

/// <summary>Bank-reconciliation R24, managed-funds R33: the parameters of report <c>bank-reconciliation</c>, with a client money
/// account or a fund bank account, and their scope check.</summary>
public static class BankReconciliationBinder
{
    public const string Code = "bank-reconciliation";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static BankReconciliationBinding Bind(JsonElement parameters)
    {
        BankReconciliationInput input;
        try
        {
            input = parameters.Deserialize<BankReconciliationInput>(Options) ?? throw Invalid();
        }
        catch (JsonException)
        {
            throw Invalid();
        }

        var clientMoneyAccountId = input.ClientMoneyAccountId == Guid.Empty ? null : input.ClientMoneyAccountId;
        var fundBankAccountId = input.FundBankAccountId == Guid.Empty ? null : input.FundBankAccountId;
        if (clientMoneyAccountId is not null && fundBankAccountId is not null)
        {
            throw new ValidationException([
                new ValidationFailure("fundBankAccountId", PoolRecords.NotBothBanks)
            ]);
        }

        if (clientMoneyAccountId is null && fundBankAccountId is null)
        {
            throw new ValidationException([
                new ValidationFailure("clientMoneyAccountId", "clientMoneyAccountId is required.")
            ]);
        }

        var reconciliationId = input.ReconciliationId == Guid.Empty ? null : input.ReconciliationId;
        var snapshot = JsonSerializer.Serialize(new BankReconciliationInput(clientMoneyAccountId, fundBankAccountId, reconciliationId), Options);
        return new BankReconciliationBinding(clientMoneyAccountId, fundBankAccountId, reconciliationId, snapshot);
    }

    /// <summary>CheckScope: the bank account is the Tenant's and of the kind of its parameter, and the run, when named, is one of it (else 404).</summary>
    public static async Task<ClientMoneyAccount> EnsureScopeAsync(
        IApplicationDbContext db,
        int tenantId,
        BankReconciliationBinding binding,
        CancellationToken cancellationToken)
    {
        var account = await db.ClientMoneyAccounts.AsNoTracking().Named(binding.ClientMoneyAccountId, binding.FundBankAccountId)
                          .SingleOrDefaultAsync(row => row.TenantId == tenantId, cancellationToken)
                      ?? throw (binding.FundBankAccountId is { } ofFund
                          ? new NotFoundException("Fund bank account", ofFund)
                          : new NotFoundException("Client money account", binding.ClientMoneyAccountId!.Value));
        if (binding.ReconciliationId is Guid runId
            && !await db.BankReconciliations.AsNoTracking().AnyAsync(
                row => row.PublicId == runId && row.TenantId == tenantId && row.ClientMoneyAccountId == account.Id,
                cancellationToken))
        {
            throw new NotFoundException("Bank reconciliation", runId);
        }

        return account;
    }

    private static ValidationException Invalid() => new([
        new ValidationFailure("parameters", "parameters are not valid.")
    ]);

    private sealed record BankReconciliationInput(
        [property: JsonPropertyName("clientMoneyAccountId")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? ClientMoneyAccountId,
        [property: JsonPropertyName("fundBankAccountId")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? FundBankAccountId,
        [property: JsonPropertyName("reconciliationId")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        Guid? ReconciliationId);
}

/// <summary>The bound parameters: exactly one of the two accounts is set.</summary>
public sealed record BankReconciliationBinding(
    Guid? ClientMoneyAccountId, Guid? FundBankAccountId, Guid? ReconciliationId, string SnapshotJson);

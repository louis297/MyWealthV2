using System.Text.Json.Serialization;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ClientMoneyAccounts;

/// <summary>Client money account item (docs/features/client-money-accounts.md §8.1).</summary>
public sealed class ClientMoneyAccountDto
{
    public required Guid Id { get; init; }

    public required Guid TenantId { get; init; }

    /// <summary>Managed-funds R17: the fund, on a fund bank account only; a client money account has no such field.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ManagedFundId { get; init; }

    public required string Currency { get; init; }

    public required string BankName { get; init; }

    public required string AccountName { get; init; }

    public required string AccountNumber { get; init; }

    /// <summary>The bank connection its statement is read through (deposit-matching R2).</summary>
    public required string BankConnection { get; init; }

    public required bool IsActive { get; init; }

    /// <summary>How the last read of its statement went; <c>null</c> until the first read was tried (deposit-matching R4).</summary>
    public ClientMoneyAccountFeedDto? BankFeed { get; init; }

    public required string RowVersion { get; init; }

    public required DateTimeOffset Created { get; init; }

    public static ClientMoneyAccountDto From(
        ClientMoneyAccount row, Tenant tenant, BankFeedCursor? cursor = null, Guid? managedFundId = null) => new()
    {
        Id = row.PublicId,
        TenantId = tenant.PublicId,
        ManagedFundId = managedFundId,
        Currency = row.Currency,
        BankName = row.BankName,
        AccountName = row.AccountName,
        AccountNumber = row.AccountNumber,
        BankConnection = row.BankConnection,
        IsActive = row.IsActive,
        BankFeed = cursor is null
            ? null
            : new ClientMoneyAccountFeedDto(cursor.LastSucceededAt, cursor.LastFailedAt, cursor.LastFailure?.ToString()),
        RowVersion = Convert.ToBase64String(row.RowVersion ?? []),
        Created = row.Created
    };
}

public sealed record CreatedClientMoneyAccountDto(Guid Id);

/// <summary>Feed status of a client money account (deposit-matching R4). Never carries a message from the party.</summary>
public sealed record ClientMoneyAccountFeedDto(
    DateTimeOffset? LastSucceededAt,
    DateTimeOffset? LastFailedAt,
    string? LastFailure);

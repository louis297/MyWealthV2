using System.Text.Json.Serialization;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Reports.CustomerUnitConfirmation;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R41 (docs/features/fund-dealing.md): a dealing instruction as a list item has it. <c>Requested…</c>
/// is what was entered; <c>Units</c>, <c>Price</c> and <c>Amount</c> are <c>null</c> until it is dealt.</summary>
public class DealingInstructionDto
{
    internal DealingInstructionDto(
        DealingInstruction row, ManagedFund fund, string symbol, OwnedAccount owned, DealingSettlement? settlement, UnitDocumentsDto documents)
    {
        Id = row.PublicId;
        Kind = row.Kind.ToString();
        Status = row.Status.ToString();
        ManagedFundId = fund.PublicId;
        ManagedFundName = fund.Name;
        Symbol = symbol;
        AccountId = owned.Account.PublicId;
        AccountName = owned.Account.Name;
        CustomerId = owned.Customer!.PublicId;
        CustomerName = owned.Customer.Name;
        Currency = fund.BaseCurrency.Trim();
        Form = row.Form?.ToString();
        RequestedAmount = row.RequestedAmount;
        RequestedUnits = row.RequestedUnits;
        PricingDay = row.PricingDay;
        CutOffAt = row.CutOffAt;
        Units = row.Units;
        Price = row.Price;
        Amount = row.Amount;
        EnteredAt = row.EnteredAt;
        Settled = row.Status == DealingInstructionStatus.Dealt && (row.Amount == 0m || settlement?.ReceivedAt is not null);
        RejectedReason = row.RejectedReason?.ToString();
        Documents = documents;
    }

    public Guid Id { get; }

    public string Kind { get; }

    public string Status { get; }

    public Guid ManagedFundId { get; }

    public string ManagedFundName { get; }

    public string Symbol { get; }

    public Guid AccountId { get; }

    public string AccountName { get; }

    public Guid CustomerId { get; }

    public string CustomerName { get; }

    public string Currency { get; }

    /// <summary>How a redemption was asked for; <c>null</c> on an application.</summary>
    public string? Form { get; }

    public decimal? RequestedAmount { get; }

    public decimal? RequestedUnits { get; }

    public DateOnly PricingDay { get; }

    public DateTimeOffset CutOffAt { get; }

    public decimal? Units { get; }

    public decimal? Price { get; }

    public decimal? Amount { get; }

    public DateTimeOffset EnteredAt { get; }

    /// <summary>R12: whether its money has reached the other pool, or it has none.</summary>
    public bool Settled { get; }

    public string? RejectedReason { get; }

    /// <summary>R40: the Unit Confirmation of the deal.</summary>
    public UnitDocumentsDto Documents { get; }
}

/// <summary>Fund-dealing R42: a dealing instruction read by itself. The memo, the two persons and the dealing settlement are
/// <c>null</c> for a Customer.</summary>
public sealed class DealingInstructionDetailDto : DealingInstructionDto
{
    internal DealingInstructionDetailDto(
        DealingInstruction row, ManagedFund fund, string symbol, OwnedAccount owned, DealingSettlement? settlement, UnitDocumentsDto documents)
        : base(row, fund, symbol, owned, settlement, documents)
    {
        FirstPricingDay = row.FirstPricingDay;
        AllUnits = row.AllUnits;
        DealtAt = row.DealtAt;
        CancelledAt = row.CancelledAt;
        RowVersion = Convert.ToBase64String(row.RowVersion ?? []);
    }

    /// <summary>The pricing day it was entered for; <c>PricingDay</c> is a later one when that day had no price (R18).</summary>
    [JsonPropertyOrder(1)]
    public DateOnly FirstPricingDay { get; }

    /// <summary>Whether it still waits and its cut-off has not passed (R11).</summary>
    [JsonPropertyOrder(1)]
    public required bool CanCancel { get; init; }

    [JsonPropertyOrder(1)]
    public required PersonRefDto? EnteredBy { get; init; }

    [JsonPropertyOrder(1)]
    public required string? Memo { get; init; }

    [JsonPropertyOrder(1)]
    public bool AllUnits { get; }

    [JsonPropertyOrder(1)]
    public DateTimeOffset? DealtAt { get; }

    [JsonPropertyOrder(1)]
    public required Guid? TransactionId { get; init; }

    [JsonPropertyOrder(1)]
    public required Guid? DealingSettlementId { get; init; }

    [JsonPropertyOrder(1)]
    public required PersonRefDto? CancelledBy { get; init; }

    [JsonPropertyOrder(1)]
    public DateTimeOffset? CancelledAt { get; }

    [JsonPropertyOrder(2)]
    public string RowVersion { get; }
}

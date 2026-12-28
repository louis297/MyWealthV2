using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>Fund-units R44: the register of a fund, now (<c>Date</c> is <c>null</c>) or at the end of a day.</summary>
public sealed record UnitRegisterDto(
    Guid ManagedFundId, DateOnly? Date, decimal UnitsOnIssue, IReadOnlyList<UnitHolderDto> Items, int Page, int PageSize, int TotalCount);

/// <summary>Fund-units R44: an Account whose units are not 0. The name and the address are those of the Customer now.</summary>
public sealed record UnitHolderDto(
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    DueDiligenceAddressDto? Address,
    decimal Units,
    DateOnly FirstIssuedOn,
    DateOnly LastChangedOn);

/// <summary>Fund-units R45, fund-dealing R45: a line of the register, with why it was written and what moved the units. A line of a
/// compensation names its pricing error (fund-pricing-errors R44), and one of tax its tax line (fund-tax R42).</summary>
public sealed record UnitRegisterLineDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    Guid CustomerId,
    string CustomerName,
    DateOnly Date,
    string Kind,
    decimal Units,
    DateTimeOffset RecordedAt,
    string Reason,
    Guid? DealingInstructionId,
    Guid TransactionId,
    Guid? PricingErrorId,
    Guid? FundTaxLineId);

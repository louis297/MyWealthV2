using MyWealthV2.Application.Reports.CustomerTradeConfirmation;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation;

/// <summary>Fund-dealing R40: the confirmation of a dealt instruction; <c>null</c> when there is none.</summary>
public sealed record UnitDocumentsDto(TradeDocumentDto? Confirmation);

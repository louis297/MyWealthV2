using FluentValidation.Results;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Instruments;

/// <summary>Fund-units R6: what a unit Instrument refuses. A unit comes into an Account and leaves it only through a line of
/// the unit register, so every other flow asks here, with the key of its own field. No flow tests the symbol.</summary>
internal static class FundUnitGuard
{
    public const string IssuedByFundMessage = "A unit of a managed fund is issued and cancelled by its fund.";

    public const string PortfolioTargetMessage = "A unit of a managed fund cannot be a target of a portfolio.";

    public const string CorporateActionMessage = "A unit of a managed fund takes no corporate action.";

    public const string SetUpOnFundMessage = "The unit of a managed fund is set up on its fund.";

    /// <summary>400 at <paramref name="field"/> when the Instrument is the unit of a managed fund.</summary>
    public static void Refuse(Instrument instrument, string field, string message = IssuedByFundMessage)
    {
        if (instrument.IsFundUnit)
        {
            throw new ValidationException([new ValidationFailure(field, message)]);
        }
    }

    /// <summary>The name, the symbol and the state of a unit are its fund's.</summary>
    public static void RefuseChange(Instrument instrument) => Refuse(instrument, string.Empty, Instrument.UnitChangedOnFundMessage);
}

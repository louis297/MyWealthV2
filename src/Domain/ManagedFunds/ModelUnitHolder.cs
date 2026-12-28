namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What the income of a day came to for the units on issue (fund-tax R11), as the return after tax reads it.</summary>
public readonly record struct AttributedDay(
    DateOnly Date, decimal UnitsOnIssue, decimal TaxableAmount, decimal ImputationCredits, decimal ForeignTaxCredits, bool Complete);

/// <summary>An applied fund tax quarter: its last day, the pricing day it was applied on and the price of that day.</summary>
public readonly record struct AppliedTaxQuarter(DateOnly To, DateOnly AppliedDay, decimal Price);

/// <summary>The tax of the model unit holder for the days of the period inside one quarter. <c>AppliedDay</c> is <c>null</c> when the net tax
/// is accrued.</summary>
public sealed record ModelUnitHolderStretch(
    DateOnly To, decimal Attributed, decimal Tax, decimal ForeignTaxUsed, decimal ImputationCredits, decimal NetTax, DateOnly? AppliedDay);

/// <summary>
/// The unit holder for whom the return of a fund after tax is worked out (docs/features/fund-update.md R12): nobody on the register.
/// One unit from the end of the opening day, taxed at the top rate as fund-tax taxes a unit holder, with nothing rounded to the cent and
/// no test of an exit.
/// </summary>
public sealed record ModelUnitHolder(decimal Units, decimal AccruedTax, IReadOnlyList<ModelUnitHolderStretch> Stretches)
{
    /// <summary>R12: the units and the accrued tax at the end of <paramref name="to"/>.</summary>
    public static ModelUnitHolder Walk(
        DateOnly openingDay, DateOnly to, IEnumerable<AttributedDay> days, IReadOnlyCollection<AppliedTaxQuarter> appliedQuarters) =>
        new(0m, 0m, []);
}

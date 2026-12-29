using MyWealthV2.Domain.Tax;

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
    /// <summary>R12: the figures are kept to 12 decimals.</summary>
    private const int Decimals = 12;

    /// <summary>R12: the units and the accrued tax at the end of <paramref name="to"/>. Each day is taken with the units of the end of the
    /// day before, and the days inside one quarter are taxed together. A quarter that is applied inside the period cancels units, or
    /// adds them, at the end of its applied day; the net tax of any other is accrued. The last quarter of a fund ends on
    /// <paramref name="multiRatePieTo"/>, its last PIE day, when it has one (fund-limits R25).</summary>
    public static ModelUnitHolder Walk(
        DateOnly openingDay, DateOnly to, IEnumerable<AttributedDay> days, IReadOnlyCollection<AppliedTaxQuarter> appliedQuarters,
        DateOnly? multiRatePieTo = null)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(appliedQuarters);
        var byDay = days.Where(day => day.Date > openingDay && day.Date <= to && day.UnitsOnIssue > 0m).ToDictionary(day => day.Date);
        var stretches = new List<ModelUnitHolderStretch>();
        var toApply = new List<(AppliedTaxQuarter Quarter, decimal NetTax)>();
        var (units, accrued, carried) = (1m, 0m, 0m);
        var (taxable, imputation, foreignTax) = (0m, 0m, 0m);
        for (var day = openingDay.AddDays(1); day <= to; day = day.AddDays(1))
        {
            if (byDay.TryGetValue(day, out var income))
            {
                taxable += units * income.TaxableAmount / income.UnitsOnIssue;
                imputation += units * income.ImputationCredits / income.UnitsOnIssue;
                foreignTax += units * income.ForeignTaxCredits / income.UnitsOnIssue;
            }

            var quarter = FundTaxRules.QuarterOf(day);
            var ends = day == quarter.To || day == multiRatePieTo;
            if (ends || day == to)
            {
                var stretch = Tax(day, taxable, imputation, carried + Round(foreignTax), out var left);
                carried = quarter.Quarter == FundTaxRules.LastQuarter ? 0m : left;
                (taxable, imputation, foreignTax) = (0m, 0m, 0m);

                // A stretch that ends inside its quarter is accrued, and so is a quarter that is applied after the period or not yet.
                if (ends && appliedQuarters.Where(row => row.To == day && row.AppliedDay <= to).Take(1).ToList() is [var applied])
                {
                    stretch = stretch with { AppliedDay = applied.AppliedDay };
                    toApply.Add((applied, stretch.NetTax));
                }
                else
                {
                    accrued += stretch.NetTax;
                }

                stretches.Add(stretch);
            }

            foreach (var (applied, netTax) in toApply.Where(row => row.Quarter.AppliedDay == day))
            {
                units -= Round(netTax / applied.Price);
            }
        }

        return new ModelUnitHolder(units, accrued, stretches);
    }

    /// <summary>R12, fund-tax R16: the foreign tax is used first and only up to the tax, then the imputation credits in full. What is
    /// <paramref name="left"/> of the foreign tax goes to the next stretch of the same tax year.</summary>
    private static ModelUnitHolderStretch Tax(DateOnly to, decimal taxable, decimal imputation, decimal foreignTax, out decimal left)
    {
        var (attributed, imputationCredits) = (Round(taxable), Round(imputation));
        var tax = Round(PrescribedInvestorRates.Top / 100m * attributed);
        var used = Math.Min(foreignTax, Math.Max(tax, 0m));
        left = foreignTax - used;
        return new ModelUnitHolderStretch(to, attributed, tax, used, imputationCredits, tax - used - imputationCredits, null);
    }

    internal static decimal Round(decimal value) => decimal.Round(value, Decimals, MidpointRounding.AwayFromZero);
}

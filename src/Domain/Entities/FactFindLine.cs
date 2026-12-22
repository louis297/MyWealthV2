using MyWealthV2.Domain.FactFinds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>Fact-finds R9, R10: one line of the financial situation in a version, for something that is not an Account on the
/// platform. It has no id on the wire; its place is the order it was sent in.</summary>
public class FactFindLine : BaseEntity
{
    private FactFindLine()
    {
    }

    public int TenantId { get; private set; }

    public int VersionId { get; private set; }

    public int Position { get; private set; }

    public FactFindLineKind Kind { get; private set; }

    public string Name { get; private set; } = null!;

    public decimal AmountValue { get; private set; }

    public string Currency { get; private set; } = null!;

    /// <summary>For one year when the line is income or spending; the value or the balance on the stated day when it is an
    /// asset or a debt.</summary>
    public Money Amount => Money.Create(AmountValue, Currency);

    internal static FactFindLine Create(int tenantId, int position) => new() { TenantId = tenantId, Position = position };

    /// <summary>Takes what a line of a write says, once it was found to be storable.</summary>
    internal void Set(FactFindLineEntry entry)
    {
        var amount = Money.Create(entry.Amount!.Value, entry.Currency!);
        Kind = entry.Kind!.Value;
        Name = FactFindContent.Normalise(entry.Name)!;
        AmountValue = amount.Amount;
        Currency = amount.Currency;
    }
}

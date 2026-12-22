namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Portfolio-purpose R14, R15: the name of a risk profile that the firm says a portfolio suits. A name and not a key: the list
/// of the firm changes without the portfolio. Built only by <see cref="Portfolio"/>, which passes its own <c>TenantId</c> down.
/// </summary>
public class PortfolioSuitedProfile : BaseAuditableEntity
{
    private PortfolioSuitedProfile()
    {
    }

    public int TenantId { get; private set; }

    public int PortfolioId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    internal static PortfolioSuitedProfile Create(int tenantId, string name) => new() { TenantId = tenantId, Name = name };

    internal void Respell(string name) => Name = name;
}

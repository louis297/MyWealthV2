namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-screening R9: who searched. <c>Provider</c>: the worker asked the Tenant's screening
/// provider; <c>OwnSearch</c>: a person of the firm searched and recorded it (R15).</summary>
public enum ScreeningKind
{
    Provider = 0,
    OwnSearch = 1
}

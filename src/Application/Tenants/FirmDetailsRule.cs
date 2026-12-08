using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Tenants;

/// <summary>
/// Customer-statement R30: <c>firmDetails</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>. Each member is a
/// text or null; a member that is omitted, null or blank is none.
/// </summary>
public sealed class FirmDetailsInput
{
    public string? Name { get; init; }

    public string? Address { get; init; }

    public string? Contact { get; init; }

    public string? Note { get; init; }
}

/// <summary>Customer-statement R30: the firm details on the tenant item, each a string or null.</summary>
public sealed record FirmDetailsDto(string? Name, string? Address, string? Contact, string? Note)
{
    public static FirmDetailsDto From(FirmDetails details) => new(details.Name, details.Address, details.Contact, details.Note);
}

/// <summary>Customer-statement R30: refuses firm details that R29 refuses, at <c>errors.FirmDetails</c>.</summary>
public static class FirmDetailsRule
{
    public static IRuleBuilderOptionsConditions<T, FirmDetailsInput?> MustBeFirmDetails<T>(this IRuleBuilder<T, FirmDetailsInput?> rule) =>
        rule.Custom((input, context) =>
        {
            if (input is not null && FirmDetails.Refusal(input.Name, input.Address, input.Contact, input.Note) is { } refusal)
            {
                context.AddFailure(refusal);
            }
        });

    public static FirmDetails ToFirmDetails(FirmDetailsInput input) =>
        FirmDetails.Create(input.Name, input.Address, input.Contact, input.Note);
}

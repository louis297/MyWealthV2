namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>Back-office-managed-funds BO-F4, BO-F5: where a refused new account of a fund is shown: at the fields of the form by their
/// key in <c>errors</c>, and over the form. A write on a Closed fund answers under the empty key (managed-funds §8.2).</summary>
public sealed record FundAccountRefusal(IReadOnlyDictionary<string, string> AtFields, string? OverForm)
{
    public static readonly FundAccountRefusal None = new(new Dictionary<string, string>(), null);

    /// <summary>The refusal for a form with the <paramref name="fields"/>. What none of them can show goes over the form.</summary>
    public static FundAccountRefusal From(PlatformApiException exception, IReadOnlyCollection<string> fields)
    {
        var errors = ValidationErrors.From(exception);
        if (errors.Count == 0)
        {
            return new FundAccountRefusal(None.AtFields, LedgerText.Problem(exception));
        }

        var atFields = fields.Where(errors.ContainsKey).ToDictionary(field => field, field => errors[field]);
        var other = errors.Keys.FirstOrDefault(key => !atFields.Keys.Contains(key, StringComparer.OrdinalIgnoreCase));
        return new FundAccountRefusal(atFields, other is null ? null : errors[other]);
    }
}

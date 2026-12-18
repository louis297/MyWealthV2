namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A checkbox for one name of a list the server takes, such as a change of the review settings or a
/// monitoring rule.</summary>
public sealed class NamedChoice(string name, string label)
{
    public string Name { get; } = name;

    public string Label { get; } = label;

    public bool Ticked { get; set; }
}

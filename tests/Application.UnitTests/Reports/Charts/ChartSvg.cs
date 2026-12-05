using System.Globalization;
using System.Xml.Linq;

namespace MyWealthV2.Application.UnitTests.Reports.Charts;

/// <summary>Reads an SVG of <c>ReportChart</c> as XML.</summary>
internal static class ChartSvg
{
    public static readonly XNamespace Ns = "http://www.w3.org/2000/svg";

    public static XElement Parse(string svg) => XDocument.Parse(svg).Root!;

    /// <summary>The elements of <paramref name="name"/> with the class <paramref name="cls"/>, in document order.</summary>
    public static List<XElement> Of(this XElement root, string name, string cls) =>
        root.Descendants(Ns + name).Where(element => (string?)element.Attribute("class") == cls).ToList();

    public static double Number(this XElement element, string attribute) =>
        double.Parse((string)element.Attribute(attribute)!, CultureInfo.InvariantCulture);

    public static string? Text(this XElement element, string attribute) => (string?)element.Attribute(attribute);

    /// <summary>The place of an element in the document, to tell what is drawn over what.</summary>
    public static int Order(this XElement root, XElement element) => root.DescendantsAndSelf().ToList().IndexOf(element);
}

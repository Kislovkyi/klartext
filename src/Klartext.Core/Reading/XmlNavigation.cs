using System.Globalization;
using System.Xml.Linq;

namespace Klartext.Reading;

/// <summary>
/// Paths like "Party/PostalAddress/CityName" by local name. Namespaces are left out on purpose:
/// they differ between versions of the same format and never change the meaning.
/// </summary>
internal static class XmlNavigation
{
    public static IEnumerable<XElement> All(this XElement? element, string path)
    {
        IEnumerable<XElement> found = element is null ? [] : [element];
        foreach (var name in path.Split('/'))
        {
            found = found.SelectMany(e => e.Elements().Where(c => c.Name.LocalName == name));
        }
        return found;
    }

    public static XElement? At(this XElement? element, string path) => element.All(path).FirstOrDefault();

    /// <summary>Trimmed text, or null if the element is missing or empty.</summary>
    public static string? Text(this XElement? element, string path) => element.At(path).Value();

    public static string? Value(this XElement? element) => element?.Value.Trim() is { Length: > 0 } text ? text : null;

    public static string? Attr(this XElement? element, string name) =>
        element?.Attributes().FirstOrDefault(a => a.Name.LocalName == name)?.Value.Trim() is { Length: > 0 } text ? text : null;

    /// <summary>No invoice needs a hundred billion of anything, and with larger numbers the checks would leave the range of decimal.</summary>
    private const decimal Largest = 100_000_000_000m;

    public static decimal? Number(this XElement? element) =>
        decimal.TryParse(element.Value(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && Math.Abs(number) < Largest ? number : null;

    /// <summary>How many units a price is for. One, unless something sensible is there to divide by.</summary>
    public static decimal PriceQuantity(this XElement? element, string path) => element.Number(path) is { } quantity and >= 0.000001m ? quantity : 1;

    public static decimal? Number(this XElement? element, string path) => element.At(path).Number();

    public static decimal Amount(this XElement? element, string path) => element.Number(path) ?? 0;

    /// <summary>XML Schema allows to write true as 1.</summary>
    public static bool Flag(this XElement? element, string path) => element.Text(path) is "true" or "1";

    /// <summary>UBL writes 2026-01-31, CII writes 20260131.</summary>
    public static DateOnly? Date(this XElement? element, string path)
    {
        var text = element.Text(path);
        if (text is null) return null;
        if (text.Length >= 10 && DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso)) return iso;
        if (text.Length >= 8 && DateOnly.TryParseExact(text[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var basic)) return basic;
        return null;
    }

    public static IReadOnlyList<string> Texts(this XElement? element, string path) =>
        [.. element.All(path).Select(e => e.Value()).OfType<string>()];

    public static Period? Period(DateOnly? from, DateOnly? to) => from is null && to is null ? null : new Period(from, to);
}

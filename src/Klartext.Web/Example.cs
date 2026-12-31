using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Klartext.Web;

/// <summary>The invented invoices, for somebody who has none at hand.</summary>
public static partial class Example
{
    /// <summary>The files are right for this day: a week after the invoice, with three days left for the discount.</summary>
    private static readonly DateOnly Written = new(2026, 12, 22);

    /// <summary>All dates move along with today. Otherwise the discount runs out and the invoice is overdue.</summary>
    public static byte[] Read(string name, DateOnly today)
    {
        using var resource = typeof(Example).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(resource);
        var days = today.DayNumber - Written.DayNumber;

        var xml = Date().Replace(reader.ReadToEnd(), date =>
            DateOnly.ParseExact(date.Value, "yyyyMMdd", CultureInfo.InvariantCulture).AddDays(days).ToString("yyyyMMdd", CultureInfo.InvariantCulture));

        // the first date is the one of the invoice, and its number has the same year
        var issued = Date().Match(xml).ValueSpan[..4];
        return Encoding.UTF8.GetBytes(xml.Replace("-2026-", $"-{issued}-", StringComparison.Ordinal));
    }

    [GeneratedRegex("""(?<=<udt:DateTimeString format="102">)[0-9]{8}(?=<)""")]
    private static partial Regex Date();
}

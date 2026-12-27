using System.Globalization;
using System.Text.RegularExpressions;

namespace Klartext.Reading;

/// <summary>
/// EN 16931 has no field for discounts on early payment. XRechnung fits them into the text of
/// the payment terms, one per line: #SKONTO#TAGE=14#PROZENT=2.00#BASISBETRAG=100.00#
/// </summary>
internal static partial class PaymentTerms
{
    public static (string? Text, IReadOnlyList<CashDiscount> Discounts) Read(IEnumerable<string> notes)
    {
        var discounts = new List<CashDiscount>();
        var rest = new List<string>();
        foreach (var line in notes.SelectMany(n => n.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)))
        {
            var match = Skonto().Match(line);
            if (!match.Success)
            {
                rest.Add(line);
                continue;
            }
            var percent = Parse(match.Groups["percent"].Value);
            if (percent > 0)
            {
                decimal? of = match.Groups["base"].Success ? Parse(match.Groups["base"].Value) : null;
                discounts.Add(new(int.Parse(match.Groups["days"].Value, CultureInfo.InvariantCulture), percent, of));
            }
        }
        return (rest.Count == 0 ? null : string.Join('\n', rest), discounts);
    }

    private static decimal Parse(string number) => decimal.Parse(number, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^#SKONTO#TAGE=(?<days>[0-9]{1,4})#PROZENT=(?<percent>[0-9]{1,3}(\.[0-9]{1,6})?)#(BASISBETRAG=(?<base>-?[0-9]{1,11}(\.[0-9]{1,6})?)#)?$")]
    private static partial Regex Skonto();
}

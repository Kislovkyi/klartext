namespace Klartext;

public static class VatId
{
    /// <summary>
    /// What follows the country in the VAT IDs of the EU and Northern Ireland, written like the Commission
    /// does in the questions and answers about VIES (item 11): 9 is a digit, L a letter, X one of both, and
    /// S can also be + or *. Everything else stands for itself. Three things differ from that list: Greece
    /// uses EL there and EN 16931 allows GR as well, the last letter of new Irish numbers is not always an
    /// I, and Spain has two shapes because the first and the last character are never both digits.
    /// </summary>
    private static readonly Dictionary<string, string[]> Shapes = new()
    {
        ["AT"] = ["U99999999"], ["BE"] = ["0999999999", "1999999999"], ["BG"] = ["999999999", "9999999999"], ["CY"] = ["99999999L"],
        ["CZ"] = ["99999999", "999999999", "9999999999"], ["DE"] = ["999999999"], ["DK"] = ["99999999"], ["EE"] = ["999999999"], ["EL"] = ["999999999"],
        ["ES"] = ["L9999999X", "99999999L"], ["FI"] = ["99999999"], ["FR"] = ["XX999999999"], ["GR"] = ["999999999"], ["HR"] = ["99999999999"],
        ["HU"] = ["99999999"], ["IE"] = ["9S99999L", "9999999LL"], ["IT"] = ["99999999999"], ["LT"] = ["999999999", "999999999999"], ["LU"] = ["99999999"],
        ["LV"] = ["99999999999"], ["MT"] = ["99999999"], ["NL"] = ["SSSSSSSSSSSS"], ["PL"] = ["9999999999"], ["PT"] = ["999999999"],
        ["RO"] = [.. Enumerable.Range(2, 9).Select(digits => new string('9', digits))], ["SE"] = ["999999999999"], ["SI"] = ["99999999"],
        ["SK"] = ["9999999999"], ["XI"] = ["999999999", "999999999999", "GD999", "HA999"],
    };

    /// <summary>
    /// Whether the number can exist. Only the country knows whether it does. Nothing is said about
    /// countries outside of the EU, they number their businesses as they like.
    /// </summary>
    public static bool? IsPossible(string vatId)
    {
        var text = Compact(vatId);
        if (text.Length < 2 || !char.IsAsciiLetter(text[0]) || !char.IsAsciiLetter(text[1])) return false;
        if (!Shapes.TryGetValue(text[..2], out var shapes)) return null;
        return shapes.Any(shape => Fits(text[2..], shape)) && (!IsGerman(text) || HasCheckDigit(text[2..]));
    }

    public static bool IsGerman(string vatId) => Compact(vatId).StartsWith("DE", StringComparison.Ordinal);

    private static bool Fits(string text, string shape) => text.Length == shape.Length && text.Zip(shape).All(pair => pair.Second switch
    {
        '9' => char.IsAsciiDigit(pair.First),
        'L' => char.IsAsciiLetter(pair.First),
        'X' => char.IsAsciiLetterOrDigit(pair.First),
        'S' => char.IsAsciiLetterOrDigit(pair.First) || pair.First is '+' or '*',
        var itself => pair.First == itself,
    });

    /// <summary>ISO 7064, modulo 11 and 10. It finds every single wrong digit, and 98 of 100 neighbours that are swapped.</summary>
    private static bool HasCheckDigit(string digits)
    {
        var product = 10;
        foreach (var c in digits[..^1])
        {
            var sum = (c - '0' + product) % 10;
            product = (sum == 0 ? 10 : sum) * 2 % 11;
        }
        return (product + digits[^1] - '0') % 10 == 1;
    }

    /// <summary>People write DE 123 456 789, DE-123.456.789 and so on. That is not a mistake.</summary>
    private static string Compact(string vatId) => string.Concat(vatId.Where(c => !char.IsWhiteSpace(c) && c is not ('.' or '-'))).ToUpperInvariant();
}

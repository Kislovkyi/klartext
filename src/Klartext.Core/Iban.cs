namespace Klartext;

public static class Iban
{
    /// <summary>
    /// How long an IBAN is, for the 41 countries where a SEPA transfer works (EPC409-09, version 8.0
    /// from December 2025). Territories like Gibraltar or Martinique use the code of another country or
    /// their own.
    /// </summary>
    private static readonly Dictionary<string, int> Sepa = new()
    {
        ["AD"] = 24, ["AL"] = 28, ["AT"] = 20, ["BE"] = 16, ["BG"] = 22, ["CH"] = 21, ["CY"] = 28, ["CZ"] = 24, ["DE"] = 22, ["DK"] = 18,
        ["EE"] = 20, ["ES"] = 24, ["FI"] = 18, ["FR"] = 27, ["GB"] = 22, ["GI"] = 23, ["GR"] = 27, ["HR"] = 21, ["HU"] = 28, ["IE"] = 22,
        ["IS"] = 26, ["IT"] = 27, ["LI"] = 21, ["LT"] = 20, ["LU"] = 20, ["LV"] = 21, ["MC"] = 27, ["MD"] = 24, ["ME"] = 22, ["MK"] = 19,
        ["MT"] = 31, ["NL"] = 18, ["NO"] = 15, ["PL"] = 28, ["PT"] = 25, ["RO"] = 24, ["RS"] = 22, ["SE"] = 24, ["SI"] = 19, ["SK"] = 24,
        ["SM"] = 27, ["VA"] = 22,
    };

    /// <summary>Country and check digits, then the account.</summary>
    public static bool IsValid(string iban)
    {
        var text = Compact(iban);
        if (text.Length is < 15 or > 34 || !text.All(char.IsAsciiLetterOrDigit)) return false;
        if (!char.IsAsciiLetter(text[0]) || !char.IsAsciiLetter(text[1])) return false;
        if (Sepa.TryGetValue(text[..2], out var length) && text.Length != length) return false;

        // ISO 13616: move the first four characters to the end, letters become 10 to 35, modulo 97
        var remainder = 0;
        foreach (var c in text[4..] + text[..4])
        {
            remainder = char.IsAsciiDigit(c) ? remainder * 10 + (c - '0') : remainder * 100 + (c - 'A' + 10);
            remainder %= 97;
        }
        return remainder == 1;
    }

    /// <summary>Whether a SEPA transfer can reach the account.</summary>
    public static bool IsSepa(string iban) => IsValid(iban) && Sepa.ContainsKey(Compact(iban)[..2]);

    public static string Compact(string iban) => string.Concat(iban.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>In groups of four, the way it is printed.</summary>
    public static string Format(string iban) => string.Join(' ', Compact(iban).Chunk(4).Select(c => new string(c)));
}

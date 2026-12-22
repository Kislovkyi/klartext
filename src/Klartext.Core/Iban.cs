namespace Klartext;

public static class Iban
{
    /// <summary>Country and check digits, then the account. German ones always have 22 characters.</summary>
    public static bool IsValid(string iban)
    {
        var text = Compact(iban);
        if (text.Length is < 15 or > 34 || !text.All(char.IsAsciiLetterOrDigit)) return false;
        if (!char.IsAsciiLetter(text[0]) || !char.IsAsciiLetter(text[1])) return false;
        if (text.StartsWith("DE", StringComparison.Ordinal) && text.Length != 22) return false;

        // ISO 13616: move the first four characters to the end, letters become 10 to 35, modulo 97
        var remainder = 0;
        foreach (var c in text[4..] + text[..4])
        {
            remainder = char.IsAsciiDigit(c) ? remainder * 10 + (c - '0') : remainder * 100 + (c - 'A' + 10);
            remainder %= 97;
        }
        return remainder == 1;
    }

    public static string Compact(string iban) => string.Concat(iban.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();

    /// <summary>In groups of four, the way it is printed.</summary>
    public static string Format(string iban) => string.Join(' ', Compact(iban).Chunk(4).Select(c => new string(c)));
}

using System.Text;
using System.Text.RegularExpressions;

namespace Klartext.Reading;

/// <summary>
/// Older accounting programs write windows-1252 or ISO-8859-15. .NET knows them only with
/// CodePagesEncodingProvider, which makes the page half a megabyte larger for the sake of 35 characters.
/// </summary>
internal static partial class XmlText
{
    /// <summary>What windows-1252 has where Latin-1 has the control characters 80 to 9F. Five places are not in use.</summary>
    private const string Windows1252 = "€\u0081‚ƒ„…†‡ˆ‰Š‹Œ\u008DŽ\u008F\u0090‘’“”•–—˜™š›œ\u009DžŸ";

    private static readonly UTF8Encoding Utf8 = new(false, throwOnInvalidBytes: true);

    /// <summary>The text of the file, or null if XmlReader can read it by itself.</summary>
    /// <exception cref="DecoderFallbackException">The file is not in the encoding that it starts with.</exception>
    public static string? Decode(byte[] xml) =>
        // whoever saves an old file again in a new editor gets the mark of UTF-8 in front of a declaration that still says something else.
        // The mark is right, and XmlReader believes the declaration
        xml.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Utf8.GetString(xml.AsSpan(Encoding.UTF8.Preamble.Length)) : DecodeDeclared(xml);

    private static string? DecodeDeclared(byte[] xml) =>
        Declaration().Match(Encoding.Latin1.GetString(xml, 0, Math.Min(xml.Length, 200))).Groups["encoding"].Value.ToUpperInvariant() switch
        {
            // no invoice has control characters in it, so a file with one of them is not really in Latin-1. Browsers read it the same way
            "WINDOWS-1252" or "CP1252" or "ISO-8859-1" or "ISO_8859-1" or "LATIN1" =>
                Decode(xml, b => b is >= 0x80 and <= 0x9F ? Windows1252[b - 0x80] : (char)b),
            "ISO-8859-15" or "ISO_8859-15" or "LATIN9" => Decode(xml, b => b switch
            {
                0xA4 => '€',
                0xA6 => 'Š',
                0xA8 => 'š',
                0xB4 => 'Ž',
                0xB8 => 'ž',
                0xBC => 'Œ',
                0xBD => 'œ',
                0xBE => 'Ÿ',
                _ => (char)b,
            }),
            _ => null,
        };

    private static string Decode(byte[] xml, Func<byte, char> decode) => string.Create(xml.Length, (xml, decode), static (text, file) =>
    {
        for (var i = 0; i < text.Length; i++) text[i] = file.decode(file.xml[i]);
    });

    [GeneratedRegex("""^<\?xml\s[^>]*?\bencoding\s*=\s*["'](?<encoding>[A-Za-z0-9._-]+)["']""")]
    private static partial Regex Declaration();
}

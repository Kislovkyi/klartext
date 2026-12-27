using System.IO.Compression;
using System.Text;

namespace Klartext.Reading;

/// <summary>
/// ZUGFeRD and Factur-X are PDFs with the invoice attached as XML. Getting at it by the book
/// means a complete PDF parser with cross-reference tables, object streams and name trees. But
/// the attachment is an ordinary stream, so it is enough to look at every stream in the file,
/// inflate it if necessary, and take the one that turns out to be an invoice. A PDF is changed by
/// writing the new version of an object behind the old one, so the last one counts.
/// </summary>
internal static class PdfAttachment
{
    /// <summary>Stops files that are built to inflate to gigabytes.</summary>
    private const int LargestXml = 100 * 1024 * 1024;

    public static bool IsPdf(ReadOnlySpan<byte> file) => file[..Math.Min(file.Length, 1024)].IndexOf("%PDF-"u8) >= 0;

    public static byte[] FindInvoice(byte[] pdf)
    {
        var position = 0;
        byte[]? invoice = null;
        while (NextStream(pdf, ref position) is { } data)
        {
            if (LooksLikeInvoice(data.Span)) invoice = data.ToArray();
            else if (Inflate(data) is { } inflated && LooksLikeInvoice(inflated)) invoice = inflated;
        }
        if (invoice is not null) return invoice;

        // the content of an encrypted file is noise, so this is the only way to tell
        throw new InvoiceException(pdf.AsSpan().IndexOf("/Encrypt"u8) >= 0 ? Problem.EncryptedPdf : Problem.PdfWithoutXml);
    }

    private static ReadOnlyMemory<byte>? NextStream(byte[] pdf, ref int position)
    {
        while (true)
        {
            var found = pdf.AsSpan(position).IndexOf("stream"u8);
            if (found < 0) return null;
            var start = position + found + "stream"u8.Length;
            position = start;
            // the word can be anywhere, but only behind a dictionary and at the end of a line it is the keyword
            if (!pdf.AsSpan(0, start - "stream"u8.Length).TrimEnd(" \t\r\n\0\f"u8).EndsWith(">>"u8)) continue;
            if (start == pdf.Length || pdf[start] is not ((byte)'\r' or (byte)'\n')) continue;

            if (pdf[start] == '\r') start++;
            if (start < pdf.Length && pdf[start] == '\n') start++;
            var length = pdf.AsSpan(start).IndexOf("endstream"u8);
            if (length < 0) return null;
            position = start + length + "endstream"u8.Length;
            return pdf.AsMemory(start, length);
        }
    }

    private static byte[]? Inflate(ReadOnlyMemory<byte> data)
    {
        // zlib streams start with 0x78 in practice, everything else is an image or a font
        if (data.Length < 6 || data.Span[0] != 0x78) return null;
        try
        {
            using var zlib = new ZLibStream(new MemoryStream(data.ToArray()), CompressionMode.Decompress);

            // most streams are not the invoice, and the first bytes are enough to know
            var start = new byte[1024];
            var read = zlib.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
            if (!StartsLikeXml(start.AsSpan(0, read))) return null;

            var output = new MemoryStream();
            output.Write(start, 0, read);
            var buffer = new byte[81920];
            while ((read = zlib.Read(buffer)) > 0)
            {
                output.Write(buffer, 0, read);
                if (output.Length > LargestXml) return null;
            }
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static bool StartsLikeXml(ReadOnlySpan<byte> data)
    {
        var text = Encoding.UTF8.GetString(data).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        return text.StartsWith('<') && !text.StartsWith("<<", StringComparison.Ordinal) && !text.StartsWith("<?xpacket", StringComparison.Ordinal);
    }

    private static bool LooksLikeInvoice(ReadOnlySpan<byte> data)
    {
        var start = data[..Math.Min(data.Length, 4096)];
        return StartsLikeXml(start)
            && (start.IndexOf("CrossIndustryInvoice"u8) >= 0
                || start.IndexOf("CrossIndustryDocument"u8) >= 0
                || start.IndexOf("urn:oasis:names:specification:ubl:schema:xsd:Invoice"u8) >= 0
                || start.IndexOf("urn:oasis:names:specification:ubl:schema:xsd:CreditNote"u8) >= 0);
    }
}

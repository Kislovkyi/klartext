using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Klartext.Reading;

public enum Problem
{
    /// <summary>A PDF without an invoice in it, which is just a picture of one.</summary>
    PdfWithoutXml,

    /// <summary>A PDF that is locked with a password.</summary>
    EncryptedPdf,

    NotAnInvoice,

    /// <summary>ZUGFeRD 1.0 from 2014, which has little in common with today's format.</summary>
    OutdatedZugferd,

    BrokenXml,
}

public sealed class InvoiceException(Problem problem, Exception? inner = null) : Exception(problem.ToString(), inner)
{
    public Problem Problem { get; } = problem;
}

/// <param name="Xml">The XML the invoice was read from, also if it came out of a PDF. White space in front of it is gone.</param>
public sealed record InvoiceFile(Invoice Invoice, byte[] Xml, bool FromPdf)
{
    private const int LargestDocument = 100 * 1024 * 1024;

    /// <summary>The official samples have nine levels at most.</summary>
    private const int DeepestElement = 100;

    /// <summary>Lines can have parts, and these can have parts again. The official samples stop at three.</summary>
    internal const int DeepestLine = 8;

    /// <exception cref="InvoiceException">The file holds no invoice that can be read.</exception>
    public static InvoiceFile Read(byte[] file)
    {
        var fromPdf = PdfAttachment.IsPdf(file);
        var xml = XmlText.TrimStart(fromPdf ? PdfAttachment.FindInvoice(file) : file);
        var root = Load(xml);
        var invoice = root.Name.LocalName switch
        {
            "Invoice" or "CreditNote" when root.Name.NamespaceName.Contains("oasis", StringComparison.Ordinal) => UblReader.Read(root),
            "CrossIndustryInvoice" => CiiReader.Read(root),
            "CrossIndustryDocument" => throw new InvoiceException(Problem.OutdatedZugferd),
            _ => throw new InvoiceException(Problem.NotAnInvoice),
        };
        return new InvoiceFile(invoice, xml, fromPdf);
    }

    private static XElement Load(byte[] xml)
    {
        var start = Encoding.UTF8.GetString(xml, 0, Math.Min(xml.Length, 200)).TrimStart('\uFEFF');
        if (!start.StartsWith('<') && !start.Contains('\0')) throw new InvoiceException(Problem.NotAnInvoice);

        // Invoices come from strangers: no DTDs, no external entities, no endless documents.
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = LargestDocument,
        };
        try
        {
            var text = XmlText.Decode(xml);
            XmlReader Open() => text is null ? XmlReader.Create(new MemoryStream(xml), settings) : XmlReader.Create(new StringReader(text), settings);

            // a tree takes minutes to build when a hundred thousand elements are inside of each other
            using (var scan = Open())
            {
                while (scan.Read())
                {
                    if (scan.Depth > DeepestElement) throw new InvoiceException(Problem.NotAnInvoice);
                }
            }
            using var reader = Open();
            return XElement.Load(reader);
        }
        catch (Exception e) when (e is XmlException or DecoderFallbackException)
        {
            throw new InvoiceException(Problem.BrokenXml, e);
        }
    }
}

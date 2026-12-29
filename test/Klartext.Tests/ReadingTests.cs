using System.IO.Compression;
using System.Text;
using Klartext.Reading;

namespace Klartext.Tests;

public class ReadingTests
{
    private const string CreditNote = """
        <?xml version="1.0" encoding="UTF-8"?>
        <CreditNote xmlns="urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2"
            xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"
            xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
          <cbc:ID>GS-7</cbc:ID>
          <cbc:IssueDate>2026-03-01+01:00</cbc:IssueDate>
          <cbc:CreditNoteTypeCode>381</cbc:CreditNoteTypeCode>
          <cbc:Note>#REG#HRB 1</cbc:Note>
          <cbc:Note>#1 in town</cbc:Note>
          <cac:PaymentTerms><cbc:Note>#SKONTO#TAGE=14#PROZENT=2.25#
        #SKONTO#TAGE=7#PROZENT=3.00#BASISBETRAG=250.00#
        #SKONTO#TAGE=30#PROZENT=0.00#
        Or simply within a month.</cbc:Note></cac:PaymentTerms>
          <cac:CreditNoteLine>
            <cbc:ID>1</cbc:ID>
            <cbc:CreditedQuantity unitCode="KGM">2.5</cbc:CreditedQuantity>
            <cbc:LineExtensionAmount currencyID="EUR">25.00</cbc:LineExtensionAmount>
            <cac:Item><cbc:Name>Screws</cbc:Name></cac:Item>
            <cac:Price><cbc:PriceAmount currencyID="EUR">1000</cbc:PriceAmount><cbc:BaseQuantity>100</cbc:BaseQuantity></cac:Price>
          </cac:CreditNoteLine>
        </CreditNote>
        """;

    private static readonly byte[] Xml = Encoding.UTF8.GetBytes(CreditNote);

    [Fact]
    public void Reads_a_credit_note()
    {
        var invoice = InvoiceFile.Read(Xml).Invoice;

        Assert.Equal(("GS-7", "381", new DateOnly(2026, 3, 1)), (invoice.Number, invoice.TypeCode, invoice.Issued));
        var line = Assert.Single(invoice.Lines);
        Assert.Equal((2.5m, "KGM", 1000m, 100m), (line.Quantity, line.Unit, line.Price, line.PriceQuantity));
        Assert.True(Checks.Run(invoice).Single(c => c.Kind == CheckKind.LineAmounts).Passed);
    }

    [Theory]
    [InlineData("true", 5)]
    [InlineData("1", 5)]
    [InlineData("false", -5)]
    [InlineData("0", -5)]
    public void Knows_both_ways_to_write_true(string indicator, int effect)
    {
        var xml = CreditNote.Replace("<cac:CreditNoteLine>", $"<cac:AllowanceCharge><cbc:ChargeIndicator>{indicator}</cbc:ChargeIndicator><cbc:Amount>5</cbc:Amount></cac:AllowanceCharge><cac:CreditNoteLine>", StringComparison.Ordinal);

        Assert.Equal(effect, Assert.Single(InvoiceFile.Read(Encoding.UTF8.GetBytes(xml)).Invoice.Adjustments).Effect);
    }

    [Fact]
    public void Takes_the_subject_code_off_a_note_but_leaves_other_hashes_alone() =>
        Assert.Equal(["HRB 1", "#1 in town"], InvoiceFile.Read(Xml).Invoice.Notes);

    [Fact]
    public void Finds_cash_discounts_in_the_payment_terms()
    {
        var payment = InvoiceFile.Read(Xml).Invoice.Payment;

        Assert.Equal([new(14, 2.25m), new(7, 3m, 250m)], payment.CashDiscounts);
        Assert.Equal("Or simply within a month.", payment.Terms);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Finds_the_invoice_in_a_pdf(bool compressed)
    {
        var cii = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", "01.01a-INVOICE_uncefact.xml"));

        var file = InvoiceFile.Read(Pdf(Encoding.ASCII.GetBytes("BT (Invoice) Tj ET"), compressed ? Deflate(cii) : cii));

        Assert.True(file.FromPdf);
        Assert.Equal("123456XX", file.Invoice.Number);
        Assert.Equal(cii, file.Xml[..cii.Length]);
    }

    [Fact]
    public void Reads_an_attachment_that_starts_with_an_empty_line() =>
        Assert.Equal("123456XX", InvoiceFile.Read(Pdf(Deflate([.. "\r\n"u8, .. File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", "01.01a-INVOICE_uncefact.xml"))]))).Invoice.Number);

    [Theory]
    [InlineData("", Problem.NotAnInvoice)]
    [InlineData("\n \n", Problem.NotAnInvoice)]
    [InlineData("Hello", Problem.NotAnInvoice)]
    [InlineData("<html/>", Problem.NotAnInvoice)]
    [InlineData("<Invoice/>", Problem.NotAnInvoice)]
    [InlineData("<Invoice", Problem.BrokenXml)]
    [InlineData("<CrossIndustryDocument/>", Problem.OutdatedZugferd)]
    [InlineData("%PDF-1.7 1 0 obj << >> stream\nBT ET\nendstream endobj", Problem.PdfWithoutXml)]
    [InlineData("%PDF-1.7 trailer << /Encrypt 5 0 R >>", Problem.EncryptedPdf)]
    [InlineData("<!DOCTYPE a [<!ENTITY x SYSTEM 'file:///etc/passwd'>]><a>&x;</a>", Problem.BrokenXml)]
    public void Says_what_is_wrong(string content, Problem expected)
    {
        var error = Assert.Throws<InvoiceException>(() => InvoiceFile.Read(Encoding.UTF8.GetBytes(content)));

        Assert.Equal(expected, error.Problem);
    }

    private static byte[] Pdf(params byte[][] streams)
    {
        var pdf = new MemoryStream();
        pdf.Write("%PDF-1.7\n"u8);
        foreach (var stream in streams)
        {
            pdf.Write("1 0 obj\n<< /Length 1 >>\nstream\r\n"u8);
            pdf.Write(stream);
            pdf.Write("\nendstream\nendobj\n"u8);
        }
        return pdf.ToArray();
    }

    private static byte[] Deflate(byte[] data)
    {
        var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal)) zlib.Write(data);
        return output.ToArray();
    }
}

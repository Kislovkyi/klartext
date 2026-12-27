using System.Text;
using System.Xml.Linq;
using Klartext.Reading;
using Klartext.Web;

namespace Klartext.Tests;

/// <summary>Invoices come by email from people nobody knows. A file can be wrong in any way, but it must not break the page.</summary>
public class StrangersTests
{
    private static readonly string[] Files = [.. Directory.EnumerateFiles(OfficialSamplesTests.Folder, "*.xml").Order()];

    private static readonly string[] Poison =
    [
        "", " ", "-1", "0", "1", "1e20", "1e-28", "79228162514264337593543950335", "99999999999", "0.0000000001", "NaN", "٣", "-", "1,5",
        "99999999", "2026-02-31", "00010101", "true", "381", "389", "EUR", "S", "=1+1", "#SKONTO#TAGE=٣٣#PROZENT=2.00#",
        "#SKONTO#TAGE=9999#PROZENT=999.99#BASISBETRAG=99999999999999999999999999999999#", "\ud83e\udd85", "DE02120300000000202051", new string('x', 5000),
    ];

    public static TheoryData<int> Seeds => [.. Enumerable.Range(0, 300)];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Survives_a_file_that_is_wrong_in_many_places(int seed)
    {
        var random = new Random(seed);
        var root = XElement.Load(Files[random.Next(Files.Length)]);
        for (var i = random.Next(1, 25); i > 0; i--)
        {
            var elements = root.Descendants().ToList();
            var element = elements[random.Next(elements.Count)];
            switch (random.Next(5))
            {
                case 0: element.Remove(); break;
                case 1: element.AddAfterSelf(new XElement(element)); break;
                case 2 when element.DescendantsAndSelf().Count() < 200: elements[random.Next(elements.Count)].Add(new XElement(element)); break;
                default:
                    var leaves = elements.Where(e => !e.HasElements).ToList();
                    leaves[random.Next(leaves.Count)].Value = Poison[random.Next(Poison.Length)];
                    break;
            }
        }

        Open(Encoding.UTF8.GetBytes(root.ToString()));
    }

    /// <summary>Everything the page does with a file, apart from drawing it.</summary>
    private static Invoice? Open(byte[] file)
    {
        Invoice invoice;
        try
        {
            invoice = InvoiceFile.Read(file).Invoice;
        }
        catch (InvoiceException)
        {
            return null;
        }
        var checks = Checks.Run(invoice);
        foreach (var say in new[] { Language.German, Language.English })
        {
            _ = Headline.For(invoice, say) + Headline.Details(invoice, checks, say, new DateOnly(2027, 1, 1));
            foreach (var check in checks) _ = CheckText.For(check, say);
            _ = LinesCsv.Write(invoice, say);
        }
        _ = GiroCode.For(invoice);
        return invoice;
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(100_000, false)]
    public void Survives_lines_in_lines_in_lines(int depth, bool readable)
    {
        var xml = "<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\"><InvoiceLine><ID>1</ID>"
            + string.Concat(Enumerable.Repeat("<SubInvoiceLine>", depth)) + string.Concat(Enumerable.Repeat("</SubInvoiceLine>", depth)) + "</InvoiceLine></Invoice>";

        Assert.Equal(readable, Open(Encoding.UTF8.GetBytes(xml)) is not null);
    }

    [Fact]
    public void Puts_every_line_in_one_place_even_if_all_have_the_same_id()
    {
        const string line = "<IncludedSupplyChainTradeLineItem><AssociatedDocumentLineDocument><LineID>1</LineID>{0}</AssociatedDocumentLineDocument></IncludedSupplyChainTradeLineItem>";
        var xml = "<CrossIndustryInvoice><SupplyChainTradeTransaction>" + line.Replace("{0}", "", StringComparison.Ordinal)
            + string.Concat(Enumerable.Repeat(line.Replace("{0}", "<ParentLineID>1</ParentLineID>", StringComparison.Ordinal), 50)) + "</SupplyChainTradeTransaction></CrossIndustryInvoice>";

        var lines = Open(Encoding.UTF8.GetBytes(xml))!.Lines;

        Assert.Equal(51, lines.Sum(Count));
        static int Count(Line line) => 1 + line.Parts.Sum(Count);
    }

    [Theory]
    [InlineData("invoice.pdf", "123456XX")]
    [InlineData("invoice-changed.pdf", "123456-2")] // the PDF still has the old invoice in it, in front of the new one
    public void Reads_a_pdf_made_by_other_programs(string file, string number)
    {
        // the page is from ReportLab, the invoice was attached by factur-x and changed by pypdf
        var pdf = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Pdf", file));

        Assert.Equal(number, InvoiceFile.Read(pdf).Invoice.Number);
    }

    [Fact]
    public void Offers_a_giro_code_that_every_banking_app_can_read()
    {
        var invoice = new Invoice
        {
            Syntax = Syntax.Ubl,
            Number = "1",
            Payment = new Payment { MeansCode = "58", Iban = "DE02120300000000202051", AccountName = new string('ä', 80), Remittance = string.Concat(Enumerable.Repeat("🦅ü", 90)) },
            Totals = new() { Payable = 10 },
        };

        var code = GiroCode.For(invoice)!;

        Assert.InRange(new UTF8Encoding(false, throwOnInvalidBytes: true).GetByteCount(code), 300, 331);
        Assert.Null(GiroCode.For(invoice with { Payment = invoice.Payment with { Iban = "TR330006100519786457841326" } })); // valid, but not in SEPA
    }

    [Fact]
    public void Exports_no_cell_that_excel_would_run()
    {
        var invoice = new Invoice { Syntax = Syntax.Ubl, Number = "1", Lines = [new() { Id = "1", Name = "a\r=1+1\n@b" }, new() { Id = "\t=2+2", Name = "\r\n+3" }] };

        var rows = Encoding.UTF8.GetString(LinesCsv.Write(invoice, Language.English)).Split("\r\n");

        Assert.StartsWith("1,,a =1+1 @b,", rows[1], StringComparison.Ordinal);
        Assert.StartsWith("'=2+2,,'+3,", rows[2], StringComparison.Ordinal);
        Assert.Equal(4, rows.Length);
    }
}

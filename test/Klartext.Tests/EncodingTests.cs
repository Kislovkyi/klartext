using System.Text;
using Klartext.Reading;

namespace Klartext.Tests;

/// <summary>XRechnung asks for UTF-8, but not every program that writes invoices has heard of it.</summary>
public class EncodingTests
{
    private const string Seller = "Käthe Groß – “Œuvre” für 5 €";

    [Theory]
    [InlineData("windows-1252")]
    [InlineData("Windows-1252")]
    [InlineData("cp1252")]
    [InlineData("ISO-8859-15")]
    [InlineData("iso-8859-15")]
    [InlineData("UTF-8")]
    [InlineData("utf-16")]
    public void Reads_the_encoding_that_the_file_names(string name)
    {
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(name) ?? Encoding.GetEncoding(name);
        // ISO-8859-15 has a euro sign, but no dash and no quotation marks
        var seller = encoding.GetString(encoding.GetBytes(Seller));

        Assert.Equal(seller, SellerOf([.. encoding.GetPreamble(), .. encoding.GetBytes(Xml(name, Seller))]));
        Assert.Contains("Käthe Groß", seller, StringComparison.Ordinal);
        Assert.EndsWith("für 5 €", seller, StringComparison.Ordinal);
    }

    /// <summary>Every byte that can be in a text, compared with the tables that come with .NET.</summary>
    [Theory]
    [InlineData("windows-1252")]
    [InlineData("ISO-8859-15")]
    public void Knows_every_character(string name)
    {
        byte[] upper = [.. Enumerable.Range(0x80, 0x80).Select(b => (byte)b)];
        var parts = Xml(name, "|").Split('|');

        var seller = SellerOf([.. Encoding.ASCII.GetBytes(parts[0] + "["), .. upper, .. Encoding.ASCII.GetBytes("]" + parts[1])]);

        Assert.Equal($"[{CodePagesEncodingProvider.Instance.GetEncoding(name)!.GetString(upper)}]", seller);
    }

    [Fact]
    public void Takes_windows_1252_for_what_it_is_if_the_file_calls_it_Latin_1() =>
        Assert.Equal(Seller, SellerOf(CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetBytes(Xml("ISO-8859-1", Seller))));

    [Theory]
    [InlineData("windows-1252")]
    [InlineData("ISO-8859-1")]
    [InlineData("UTF-8")]
    public void Believes_the_mark_of_UTF_8_and_not_the_declaration_behind_it(string name) =>
        Assert.Equal(Seller, SellerOf([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(Xml(name, Seller))]));

    [Fact]
    public void Calls_a_file_damaged_if_its_mark_is_wrong_too() =>
        Assert.Equal(Problem.BrokenXml, Assert.Throws<InvoiceException>(() => SellerOf([.. Encoding.UTF8.GetPreamble(), .. Encoding.Latin1.GetBytes(Xml("UTF-8", "Käthe"))])).Problem);

    /// <summary>Nothing may stand before a declaration, but an empty line is no reason to ask the seller for a new file.</summary>
    [Theory]
    [InlineData("UTF-8", false)]
    [InlineData("UTF-8", true)]
    [InlineData("windows-1252", false)]
    [InlineData("utf-16", true)]
    [InlineData("utf-16BE", true)]
    public void Skips_white_space_in_front_of_the_declaration(string name, bool mark)
    {
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(name) ?? Encoding.GetEncoding(name);
        byte[] start = mark ? encoding.GetPreamble() : [];
        var xml = Xml(name, Seller);

        foreach (var blank in new[] { "\n", "\r\n", " ", "\t \r\n\n", new string(' ', 5000) })
        {
            var file = InvoiceFile.Read([.. start, .. encoding.GetBytes(blank + xml)]);

            Assert.Equal(Seller, file.Invoice.Seller.Name);
            // the page offers this for saving, and other programs are strict as well
            Assert.Equal([.. start, .. encoding.GetBytes(xml)], file.Xml);
            Assert.Equal(Seller, SellerOf([.. Encoding.ASCII.GetBytes(blank), .. start, .. encoding.GetBytes(xml)]));
        }
    }

    [Theory]
    [InlineData("Your invoice:\n", Problem.NotAnInvoice)]
    [InlineData("<!-- your invoice -->\n", Problem.BrokenXml)]
    [InlineData("\u00A0\n", Problem.NotAnInvoice)]
    public void Does_not_skip_anything_else(string text, Problem expected) =>
        Assert.Equal(expected, Assert.Throws<InvoiceException>(() => SellerOf(Encoding.UTF8.GetBytes(text + Xml("UTF-8", Seller)))).Problem);

    [Theory]
    [InlineData("UTF-8")] // the umlaut is not UTF-8
    [InlineData("klingon")]
    public void Does_not_guess(string name) =>
        Assert.Equal(Problem.BrokenXml, Assert.Throws<InvoiceException>(() => SellerOf(Encoding.Latin1.GetBytes(Xml(name, "Käthe")))).Problem);

    private static string? SellerOf(byte[] xml) => InvoiceFile.Read(xml).Invoice.Seller.Name;

    private static string Xml(string encoding, string seller) => $"""
        <?xml version="1.0" encoding="{encoding}"?>
        <Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2">
          <AccountingSupplierParty><Party><PartyLegalEntity><RegistrationName>{seller}</RegistrationName></PartyLegalEntity></Party></AccountingSupplierParty>
        </Invoice>
        """;
}

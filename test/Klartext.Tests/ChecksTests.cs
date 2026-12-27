namespace Klartext.Tests;

public class ChecksTests
{
    /// <summary>Two rates, a discount and a down payment: 3 × 100 and 2 × 50, minus 10% on the first.</summary>
    private static readonly Invoice Good = new()
    {
        Syntax = Syntax.Cii,
        Guideline = "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0",
        Number = "2026-17",
        Delivered = new DateOnly(2026, 3, 1),
        BuyerReference = "04011000-12345-03",
        Seller = new Party { Name = "Seller", TaxNumber = "1" },
        Payment = new Payment { MeansCode = "58", Iban = "DE02 1203 0000 0000 2020 51" },
        Lines =
        [
            new() { Id = "1", Quantity = 3, Price = 100, Net = 300, TaxCategory = "S", TaxRate = 19 },
            new() { Id = "2", Quantity = 2, Price = 50, Net = 100, TaxCategory = "S", TaxRate = 7 },
        ],
        Adjustments = [new(IsCharge: false, Amount: 30, Reason: null, Percent: 10, TaxCategory: "S", TaxRate: 19)],
        Taxes = [new("S", 19, 270, 51.30m, null), new("S", 7, 100, 7, null)],
        Totals = new() { Lines = 400, Allowances = 30, Net = 370, Tax = 58.30m, Gross = 428.30m, Prepaid = 100, Payable = 328.30m },
    };

    private static Check Failed(Invoice invoice) => Assert.Single(Checks.Run(invoice), c => !c.Passed);

    [Fact]
    public void Has_nothing_to_say_about_a_correct_invoice() => Assert.All(Checks.Run(Good), c => Assert.True(c.Passed, c.ToString()));

    [Fact]
    public void Names_the_line_that_is_wrong()
    {
        var invoice = Good with { Lines = [Good.Lines[0], Good.Lines[1] with { Price = 55 }] };

        Assert.Equal(new Check(CheckKind.LineAmounts, false, 110, 100, "2"), Failed(invoice));
    }

    [Fact]
    public void Notices_tax_that_does_not_match_its_rate()
    {
        var invoice = Good with { Taxes = [Good.Taxes[0] with { Amount = 50 }, Good.Taxes[1]] };

        Assert.Equal(new Check(CheckKind.TaxAmounts, false, 51.30m, 50, "19"), Failed(invoice));
    }

    [Fact]
    public void Notices_a_line_that_is_taxed_at_the_wrong_rate()
    {
        var invoice = Good with { Lines = [Good.Lines[0], Good.Lines[1] with { TaxRate = 19 }] };

        Assert.Equal((CheckKind.TaxBases, 370m, 270m), (Failed(invoice).Kind, Failed(invoice).Expected, Failed(invoice).Found));
    }

    [Fact]
    public void Notices_a_tax_rate_that_is_missing_altogether()
    {
        // everything that is there adds up, only the 7% are gone
        var invoice = Good with
        {
            Taxes = [Good.Taxes[0]],
            Totals = Good.Totals with { Tax = 51.30m, Gross = 421.30m, Payable = 321.30m },
        };

        Assert.Equal(new Check(CheckKind.TaxBases, false, 100, 0, "7"), Failed(invoice));
    }

    [Fact]
    public void Notices_a_wrong_total_of_discounts()
    {
        var invoice = Good with { Totals = Good.Totals with { Allowances = 20 } };

        Assert.Equal(new Check(CheckKind.AdjustmentTotals, false, 30, 20), Failed(invoice));
    }

    [Theory]
    [InlineData("urn:factur-x.eu:1p0:minimum")]
    [InlineData("urn:factur-x.eu:1p0:basicwl")]
    public void Does_not_miss_lines_in_a_profile_that_has_none(string guideline)
    {
        var invoice = Good with { Guideline = guideline, Lines = [], Adjustments = [], Taxes = [], Totals = new() { Net = 100, Tax = 19, Gross = 119, Payable = 119 } };

        Assert.All(Checks.Run(invoice), c => Assert.True(c.Passed, c.ToString()));
    }

    [Fact]
    public void Notices_a_forgotten_down_payment()
    {
        var invoice = Good with { Totals = Good.Totals with { Payable = 428.30m } };

        Assert.Equal(new Check(CheckKind.Payable, false, 328.30m, 428.30m), Failed(invoice));
    }

    [Fact]
    public void Notices_what_is_missing()
    {
        var invoice = Good with { Delivered = null, BuyerReference = null, Seller = new Party { Name = "Seller" } };

        Assert.Equal([CheckKind.SellerTaxId, CheckKind.DeliveryDate, CheckKind.BuyerReference], Checks.Run(invoice).Where(c => !c.Passed).Select(c => c.Kind));
    }

    [Theory]
    [InlineData("DE02120300000000202051", true)]
    [InlineData("de02 1203 0000 0000 2020 51", true)]
    [InlineData("GB82 WEST 1234 5698 7654 32", true)]
    [InlineData("DE03120300000000202051", false)] // wrong check digits
    [InlineData("DE0212030000000020205", false)] // too short
    [InlineData("[IBAN]", false)]
    public void Knows_a_valid_iban(string iban, bool valid) => Assert.Equal(valid, Iban.IsValid(iban));

    [Fact]
    public void Writes_a_giro_code()
    {
        var invoice = Good with { Payment = Good.Payment with { AccountName = "Seller GmbH", Remittance = "Invoice\n2026-17" } };

        Assert.Equal("BCD\n002\n1\nSCT\n\nSeller GmbH\nDE02120300000000202051\nEUR328.30\n\n\nInvoice 2026-17", GiroCode.For(invoice));
    }

    [Fact]
    public void Offers_no_giro_code_when_there_is_nothing_to_transfer()
    {
        Assert.Null(GiroCode.For(Good with { Payment = Good.Payment with { MeansCode = "59" } }));
        Assert.Null(GiroCode.For(Good with { Currency = "CHF" }));
        Assert.Null(GiroCode.For(Good with { TypeCode = "381" })); // here the seller has to pay
        Assert.Null(GiroCode.For(Good with { TypeCode = "389" })); // here the buyer has written it, and the seller reads it
        Assert.Null(GiroCode.For(Good with { Totals = Good.Totals with { Payable = 0 } }));
        Assert.Null(GiroCode.For(Good with { Payment = Good.Payment with { Iban = "DE03120300000000202051" } }));
    }
}

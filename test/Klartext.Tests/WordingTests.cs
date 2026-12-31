using System.Text;
using Klartext.Web;

namespace Klartext.Tests;

public class WordingTests
{
    private static readonly DateOnly Today = new(2026, 12, 20);

    private static readonly Invoice Bill = new()
    {
        Syntax = Syntax.Cii,
        Number = "17",
        Issued = new DateOnly(2026, 12, 15),
        Due = new DateOnly(2027, 1, 14),
        Seller = new Party { Name = "Kranich" },
        Payment = new Payment { MeansCode = "58", CashDiscounts = [new(3, 5), new(10, 2)] },
        Totals = new() { Gross = 1234.5m, Payable = 1234.5m },
    };

    [Fact]
    public void Says_what_to_do_in_one_sentence()
    {
        Assert.Equal("Zahle 1.234,50 € bis zum 14. Januar 2027 an Kranich.", Headline.For(Bill, Language.German));
        Assert.Equal("Pay €1,234.50 to Kranich by 14 January 2027.", Headline.For(Bill, Language.English));
    }

    [Fact]
    public void Does_not_ask_for_money_that_is_not_owed()
    {
        Assert.Equal("Kranich will take €1,234.50 from your account.", Headline.For(Bill with { Payment = new() { MeansCode = "59" } }, Language.English));
        Assert.Equal("Kranich credits you €1,234.50.", Headline.For(Bill with { TypeCode = "381" }, Language.English));
        Assert.Equal("There is nothing left to pay to Kranich.", Headline.For(Bill with { Totals = new() }, Language.English));
    }

    [Fact]
    public void Knows_that_the_buyer_can_write_the_invoice()
    {
        var bill = Bill with { TypeCode = "389", Buyer = new Party { Name = "Storch" } };

        Assert.Equal("Storch pays you €1,234.50 by 14 January 2027.", Headline.For(bill, Language.English));
        Assert.Equal("Storch zahlt dir 1.234,50 €.", Headline.For(bill with { Due = null }, Language.German));
        Assert.Equal("You owe Storch €1,234.50.", Headline.For(bill with { TypeCode = "261" }, Language.English));
        Assert.Null(Headline.Details(bill, [], Language.English, Today));
    }

    [Fact]
    public void Does_not_rush_you_when_the_money_comes_to_you()
    {
        Assert.Null(Headline.Details(Bill with { TypeCode = "381" }, [], Language.English, Today));
        Assert.True((Bill with { TypeCode = "381" }).IsCredit);
        Assert.True((Bill with { Totals = new() { Payable = -5 } }).IsCredit);
        Assert.False(Bill.IsCredit);
    }

    [Fact]
    public void Offers_the_discount_that_can_still_be_had() =>
        Assert.Equal("That is 25 days from now. If you pay by 25 December 2026, you get 2% off and pay only €1,209.81.", Headline.Details(Bill, [], Language.English, Today));

    [Fact]
    public void Counts_the_days_after_the_due_date() =>
        Assert.Equal("Das war vor 6 Tagen.", Headline.Details(Bill, [], Language.German, new DateOnly(2027, 1, 20)));

    [Fact]
    public void Holds_you_back_when_the_amounts_are_wrong() =>
        Assert.Equal("But not just yet: there are mistakes in this invoice.", Headline.Details(Bill, [new(CheckKind.TaxAmounts, false)], Language.English, Today));

    [Fact]
    public void Does_not_hold_you_back_when_the_seller_only_mistyped_the_vat_id() =>
        Assert.Equal("Das war vor 6 Tagen.", Headline.Details(Bill, [new(CheckKind.SellerVatId, false)], Language.German, new DateOnly(2027, 1, 20)));

    [Fact]
    public void Writes_a_table_that_german_excel_understands_and_does_not_run()
    {
        var invoice = Bill with { Lines = [new() { Id = "1", Name = "=1+1; \"x\"", Quantity = 1.5m, Unit = "HUR", Price = 10, Net = -15 }] };

        var csv = Encoding.UTF8.GetString(LinesCsv.Write(invoice, Language.German)).Split("\r\n");

        Assert.Equal("1;;\"'=1+1; \"\"x\"\"\";1,5;Std.;10;0;-15", csv[1]);
    }
}

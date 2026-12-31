using Klartext.Reading;
using Klartext.Web;

namespace Klartext.Tests;

/// <summary>The two invented invoices that the page offers to somebody who has none at hand.</summary>
public class ExamplesTests
{
    private static readonly DateOnly Day = new(2026, 12, 22);

    private static Invoice Open(string example, DateOnly today) => InvoiceFile.Read(Example.Read(example, today)).Invoice;

    private static IEnumerable<CheckKind> Mistakes(string example) => Checks.Run(Open(example, Day)).Where(c => !c.Passed).Select(c => c.Kind);

    [Fact]
    public void One_is_correct() => Assert.Empty(Mistakes("example"));

    [Fact]
    public void The_other_has_the_two_mistakes_that_the_readme_shows() => Assert.Equal([CheckKind.TaxAmounts, CheckKind.Iban], Mistakes("mistakes"));

    [Fact]
    public void They_say_what_the_readme_shows_on_the_day_of_its_pictures()
    {
        var invoice = Open("example", Day);

        Assert.Equal("RK-2026-0412", invoice.Number);
        Assert.Equal("Pay €685.74 to Rösterei Kranich GmbH by 14 January 2027.", Headline.For(invoice, Language.English));
        Assert.Equal(
            "That is 23 days from now. If you pay by 25 December 2026, you get 2% off and pay only €672.03.",
            Headline.Details(invoice, [], Language.English, Day));
    }

    [Theory]
    [InlineData("example")]
    [InlineData("mistakes")]
    public void They_never_get_old(string example)
    {
        // four years, so that a leap year is among them
        for (var today = Day; today < Day.AddYears(4); today = today.AddDays(1))
        {
            var invoice = Open(example, today);
            var discount = Language.English.LongDate(today.AddDays(3));

            Assert.Equal((today.AddDays(-13), today.AddDays(-7), today.AddDays(23)), (invoice.Delivered, invoice.Issued, invoice.Due));
            Assert.StartsWith($"That is 23 days from now. If you pay by {discount}, ", Headline.Details(invoice, [], Language.English, today), StringComparison.Ordinal);
            Assert.StartsWith($"RK-{invoice.Issued!.Value.Year}-041", invoice.Number, StringComparison.Ordinal);
            Assert.Equal(invoice.Number, invoice.Payment.Remittance);
        }
    }
}

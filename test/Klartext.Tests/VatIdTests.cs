using Klartext.Web;

namespace Klartext.Tests;

public class VatIdTests
{
    private static readonly Invoice Bill = new() { Syntax = Syntax.Cii, Number = "17", Delivered = new DateOnly(2026, 3, 1) };

    private static Check? CheckOf(string? vatId) =>
        Checks.Run(Bill with { Seller = new Party { VatId = vatId } }).SingleOrDefault(c => c.Kind == CheckKind.SellerVatId);

    [Theory]
    [InlineData("DE136695976", true)]
    [InlineData("de 136 695 976", true)]
    [InlineData("DE-136.695.976", true)]
    [InlineData("DE136695967", false)] // two digits swapped
    [InlineData("DE13669597", false)] // one is missing
    [InlineData("DE1366959760", false)]
    [InlineData("DE١٣٦٦٩٥٩٧٦", false)] // digits, but not the ones of a VAT ID
    [InlineData("136695976", false)] // no country
    [InlineData("12/345/67890", false)] // a tax number in the wrong place
    [InlineData("ATU12345678", true)]
    [InlineData("AT12345678", false)] // the U is part of it
    [InlineData("FRXX123456789", true)]
    [InlineData("FR123456789", false)] // a SIREN without the key in front
    [InlineData("ESX1234567X", true)]
    [InlineData("ES12345678Z", true)]
    [InlineData("ES123456789", false)] // the first and the last cannot both be digits
    [InlineData("IE1A23456B", true)]
    [InlineData("IE1234567FA", true)]
    [InlineData("NL123456789B01", true)]
    [InlineData("NL123456789", false)] // B01 is missing
    [InlineData("EL123456789", true)]
    [InlineData("GR123456789", true)]
    [InlineData("LT123456789012", true)]
    [InlineData("LT1234567890", false)] // nine or twelve, nothing between
    [InlineData("XIGD123", true)]
    [InlineData("", false)]
    public void Knows_what_a_vat_id_looks_like(string vatId, bool possible) => Assert.Equal(possible, VatId.IsPossible(vatId));

    [Theory]
    [InlineData("CHE-123.456.789 MWST")]
    [InlineData("GB123456789")]
    [InlineData("NO123456789MVA")]
    [InlineData("EU372000000")] // the one-stop shop for sellers from elsewhere
    public void Says_nothing_about_countries_it_does_not_know(string vatId)
    {
        Assert.Null(VatId.IsPossible(vatId));
        Assert.Null(CheckOf(vatId));
    }

    [Fact]
    public void Finds_every_single_wrong_digit()
    {
        foreach (var right in new[] { "136695976", "814060619", "000000003" })
        {
            for (var i = 0; i < right.Length; i++)
            {
                for (var digit = '0'; digit <= '9'; digit++)
                {
                    var typed = $"DE{right[..i]}{digit}{right[(i + 1)..]}";
                    Assert.True(VatId.IsPossible(typed) == (digit == right[i]), typed);
                }
            }
        }
    }

    [Fact]
    public void Is_one_of_the_checks()
    {
        Assert.Equal(new Check(CheckKind.SellerVatId, true, Where: "DE136695976"), CheckOf("DE136695976"));
        Assert.Equal(new Check(CheckKind.SellerVatId, false, Where: "DE136695967"), CheckOf("DE136695967"));
        Assert.Null(CheckOf(null));
    }

    [Fact]
    public void Says_which_number_is_wrong_and_what_to_do()
    {
        Assert.Equal(
            "The VAT ID of the seller cannot be right: DE136695967. Ask for a corrected invoice, or you may not get the VAT back.",
            CheckText.For(CheckOf("DE136695967")!, Language.English));
        Assert.Equal("Die Prüfziffer der USt-IdNr. stimmt", CheckText.For(CheckOf("DE136695976")!, Language.German));
        Assert.Equal("The VAT ID has the form that its country uses", CheckText.For(CheckOf("ATU12345678")!, Language.English));
    }
}

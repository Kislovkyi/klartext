using System.Globalization;
using System.Xml.Linq;
using Klartext.Reading;

namespace Klartext.Tests;

/// <summary>
/// Takes the official samples and makes one amount in them wrong, then the next one, and so on.
/// klartext promises to notice, so every single one of these mistakes has to fail a check.
/// </summary>
public class MistakesTests
{
    private static readonly string[] Amounts =
    [
        // UBL
        "InvoiceLine/LineExtensionAmount", "CreditNoteLine/LineExtensionAmount", "LegalMonetaryTotal/LineExtensionAmount",
        "LegalMonetaryTotal/TaxExclusiveAmount", "LegalMonetaryTotal/TaxInclusiveAmount", "LegalMonetaryTotal/AllowanceTotalAmount",
        "LegalMonetaryTotal/ChargeTotalAmount", "LegalMonetaryTotal/PrepaidAmount", "LegalMonetaryTotal/PayableAmount",
        "Invoice/AllowanceCharge/Amount", "TaxSubtotal/TaxableAmount", "TaxSubtotal/TaxAmount",

        // CII
        "SpecifiedTradeSettlementLineMonetarySummation/LineTotalAmount", "SpecifiedTradeSettlementHeaderMonetarySummation/LineTotalAmount",
        "SpecifiedTradeSettlementHeaderMonetarySummation/TaxBasisTotalAmount", "SpecifiedTradeSettlementHeaderMonetarySummation/GrandTotalAmount",
        "SpecifiedTradeSettlementHeaderMonetarySummation/AllowanceTotalAmount", "SpecifiedTradeSettlementHeaderMonetarySummation/ChargeTotalAmount",
        "SpecifiedTradeSettlementHeaderMonetarySummation/TotalPrepaidAmount", "SpecifiedTradeSettlementHeaderMonetarySummation/DuePayableAmount",
        "ApplicableHeaderTradeSettlement/SpecifiedTradeAllowanceCharge/ActualAmount",
        "ApplicableHeaderTradeSettlement/ApplicableTradeTax/BasisAmount", "ApplicableHeaderTradeSettlement/ApplicableTradeTax/CalculatedAmount",
    ];

    public static TheoryData<string> Samples => OfficialSamplesTests.All;

    [Theory]
    [MemberData(nameof(Samples))]
    public void Notices_every_wrong_amount(string file)
    {
        var root = XElement.Load(Path.Combine(OfficialSamplesTests.Folder, file));
        var amounts = root.Descendants().Where(e => Amounts.Any(a => Matches(e, a)) && !InSubLine(e)).ToList();
        Assert.NotEmpty(amounts);

        foreach (var amount in amounts)
        {
            var right = amount.Value;
            amount.Value = (decimal.Parse(right, CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture);
            Assert.True(HasMistake(root), $"{amount.Parent!.Name.LocalName}/{amount.Name.LocalName} {right} -> {amount.Value} was not noticed");
            amount.Value = right;
        }
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void Notices_every_missing_tax_group(string file)
    {
        var root = XElement.Load(Path.Combine(OfficialSamplesTests.Folder, file));
        var groups = root.Elements().Where(e => e.Name.LocalName == "TaxTotal").Take(1).Elements().Where(e => e.Name.LocalName == "TaxSubtotal")
            .Concat(root.Descendants().Where(e => Matches(e, "ApplicableHeaderTradeSettlement/ApplicableTradeTax"))).ToList();
        Assert.NotEmpty(groups);

        foreach (var group in groups)
        {
            var before = group.PreviousNode;
            group.Remove();
            Assert.True(HasMistake(root));
            before!.AddAfterSelf(group);
        }
    }

    private static bool HasMistake(XElement root)
    {
        CheckKind[] others = [CheckKind.Iban, CheckKind.SellerTaxId, CheckKind.SellerVatId, CheckKind.DeliveryDate, CheckKind.BuyerReference];
        using var xml = new MemoryStream();
        root.Save(xml);
        return Checks.Run(InvoiceFile.Read(xml.ToArray()).Invoice).Any(c => !c.Passed && !others.Contains(c.Kind));
    }

    private static bool Matches(XElement element, string path)
    {
        XElement? at = element;
        foreach (var name in path.Split('/').Reverse())
        {
            if (at?.Name.LocalName != name) return false;
            at = at.Parent;
        }
        return true;
    }

    /// <summary>Sub-lines are only information, their parent already has the amount.</summary>
    private static bool InSubLine(XElement element) =>
        element.Ancestors().Any(a => a.Name.LocalName == "SubInvoiceLine"
            || (a.Name.LocalName == "IncludedSupplyChainTradeLineItem" && a.Descendants().Any(d => d.Name.LocalName == "ParentLineID")));
}

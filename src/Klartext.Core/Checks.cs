namespace Klartext;

public enum CheckKind
{
    LineAmounts,
    LineTotal,
    AdjustmentTotals,
    NetTotal,
    TaxBases,
    TaxAmounts,
    GrossTotal,
    Payable,
    Iban,
    SellerTaxId,
    SellerVatId,
    DeliveryDate,
    BuyerReference,
}

/// <param name="Expected">What the amount should be, if the check is about one.</param>
/// <param name="Found">What the invoice says.</param>
/// <param name="Where">The line or tax rate that is wrong, or the VAT ID that was checked.</param>
public sealed record Check(CheckKind Kind, bool Passed, decimal? Expected = null, decimal? Found = null, string? Where = null);

/// <summary>
/// Calculates an invoice again and looks for what a bookkeeper would look for first. This is not
/// a validator: whether the XML follows every rule of XRechnung is what the official tool of
/// KoSIT is for.
/// </summary>
public static class Checks
{
    /// <summary>EN 16931 rounds every step to cents, so a line may be off by one or two of them.</summary>
    private const decimal LineTolerance = 0.02m;

    public static IReadOnlyList<Check> Run(Invoice invoice) =>
    [
        .. invoice.IsSummary ? [] : CheckDetails(invoice),
        Compare(CheckKind.GrossTotal, invoice.Totals.Net + invoice.Totals.Tax, invoice.Totals.Gross),
        Compare(CheckKind.Payable, invoice.Totals.Gross - invoice.Totals.Prepaid + invoice.Totals.Rounding + invoice.Totals.ForOthers, invoice.Totals.Payable),
        .. CheckAccount(invoice),
        new(CheckKind.SellerTaxId, (invoice.Seller.VatId ?? invoice.Seller.TaxNumber) is not null),
        .. CheckVatId(invoice),
        new(CheckKind.DeliveryDate, invoice.Delivered is not null || invoice.Period is not null || invoice.Lines.Any(l => l.Period is not null)),
        .. CheckBuyerReference(invoice),
    ];

    /// <summary>Everything that needs the lines, the discounts and the tax groups and not only the totals.</summary>
    private static IEnumerable<Check> CheckDetails(Invoice invoice) =>
    [
        CheckLines(invoice),
        Compare(CheckKind.LineTotal, invoice.Lines.Sum(l => l.Net), invoice.Totals.Lines),
        CheckAdjustments(invoice),
        Compare(CheckKind.NetTotal, invoice.Totals.Lines + invoice.Adjustments.Sum(a => a.Effect), invoice.Totals.Net),
        CheckTaxBases(invoice),
        CheckTaxAmounts(invoice),
    ];

    private static Check Compare(CheckKind kind, decimal expected, decimal found) =>
        new(kind, Cents(expected) == Cents(found), Cents(expected), Cents(found));

    private static Check CheckLines(Invoice invoice)
    {
        foreach (var line in invoice.Lines)
        {
            var expected = Cents(line.Quantity * line.Price / line.PriceQuantity + line.Adjustments.Sum(a => a.Effect));
            if (Math.Abs(expected - line.Net) > LineTolerance) return new(CheckKind.LineAmounts, false, expected, line.Net, line.Id);
        }
        return new(CheckKind.LineAmounts, true);
    }

    private static Check CheckAdjustments(Invoice invoice)
    {
        var allowances = Compare(CheckKind.AdjustmentTotals, invoice.Adjustments.Where(a => !a.IsCharge).Sum(a => a.Amount), invoice.Totals.Allowances);
        return allowances.Passed ? Compare(CheckKind.AdjustmentTotals, invoice.Adjustments.Where(a => a.IsCharge).Sum(a => a.Amount), invoice.Totals.Charges) : allowances;
    }

    /// <summary>
    /// Every tax rate has to cover exactly the lines, discounts and surcharges with that rate. And
    /// every rate has to be there: a forgotten one makes the whole invoice too cheap, and all other
    /// amounts still add up.
    /// </summary>
    private static Check CheckTaxBases(Invoice invoice)
    {
        var used = invoice.Lines.Select(l => (Category: l.TaxCategory, Rate: l.TaxRate ?? 0, Amount: l.Net))
            .Concat(invoice.Adjustments.Select(a => (Category: a.TaxCategory, Rate: a.TaxRate ?? 0, Amount: a.Effect)));
        foreach (var group in used.Where(u => u.Category is not null).GroupBy(u => (u.Category, u.Rate), u => u.Amount))
        {
            if (invoice.Taxes.Any(t => Same(group.Key.Category, group.Key.Rate, t))) continue;
            return new(CheckKind.TaxBases, false, Cents(group.Sum()), 0, Rate(group.Key.Rate));
        }
        foreach (var tax in invoice.Taxes)
        {
            var expected = invoice.Lines.Where(l => Same(l.TaxCategory, l.TaxRate, tax)).Sum(l => l.Net)
                + invoice.Adjustments.Where(a => Same(a.TaxCategory, a.TaxRate, tax)).Sum(a => a.Effect);
            if (Cents(expected) != Cents(tax.Base)) return new(CheckKind.TaxBases, false, Cents(expected), tax.Base, Rate(tax.Rate));
        }
        return new(CheckKind.TaxBases, true);
    }

    private static Check CheckTaxAmounts(Invoice invoice)
    {
        foreach (var tax in invoice.Taxes)
        {
            var expected = Cents(tax.Base * (tax.Rate ?? 0) / 100);
            if (Math.Abs(expected - tax.Amount) > LineTolerance) return new(CheckKind.TaxAmounts, false, expected, tax.Amount, Rate(tax.Rate));
        }
        return Compare(CheckKind.TaxAmounts, invoice.Taxes.Sum(t => t.Amount), invoice.Totals.Tax) with { Where = null };
    }

    private static IEnumerable<Check> CheckAccount(Invoice invoice)
    {
        if (invoice.Payment.IsTransfer && invoice.Payment.Iban is { } iban) yield return new(CheckKind.Iban, Iban.IsValid(iban));
    }

    private static IEnumerable<Check> CheckVatId(Invoice invoice)
    {
        if (invoice.Seller.VatId is { } id && VatId.IsPossible(id) is { } possible) yield return new(CheckKind.SellerVatId, possible, Where: id);
    }

    private static IEnumerable<Check> CheckBuyerReference(Invoice invoice)
    {
        var isXRechnung = invoice.Guideline?.Contains("xrechnung", StringComparison.OrdinalIgnoreCase) ?? false;
        if (isXRechnung) yield return new(CheckKind.BuyerReference, invoice.BuyerReference is not null);
    }

    private static bool Same(string? category, decimal? rate, TaxGroup tax) => category == tax.Category && (rate ?? 0) == (tax.Rate ?? 0);

    private static string Rate(decimal? rate) => $"{rate ?? 0:0.##}";

    private static decimal Cents(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}

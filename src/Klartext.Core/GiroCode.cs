using System.Globalization;

namespace Klartext;

/// <summary>
/// The text inside of a GiroCode, the QR code that banking apps in Germany and Austria turn into
/// a filled-in transfer. Defined by the European Payments Council in EPC069-12.
/// </summary>
public static class GiroCode
{
    /// <summary>Null if the invoice cannot be paid by a SEPA transfer.</summary>
    public static string? For(Invoice invoice)
    {
        if (invoice.IsCredit || invoice.IsSelfBilled) return null; // the account belongs to the one who gets the money, or to the reader
        var payment = invoice.Payment;
        var amount = invoice.Totals.Payable;
        var name = payment.AccountName ?? invoice.Payee ?? invoice.Seller.Name;
        if (!payment.IsTransfer || payment.Iban is not { } iban || !Iban.IsValid(iban) || name is null) return null;
        if (invoice.Currency != "EUR" || amount is < 0.01m or > 999_999_999.99m) return null;

        return string.Join('\n',
            "BCD",
            "002", // version that allows to leave out the BIC
            "1", // UTF-8
            "SCT", // SEPA credit transfer
            payment.Bic is { Length: 8 or 11 } bic ? bic : "",
            Cut(name, 70),
            Iban.Compact(iban),
            string.Create(CultureInfo.InvariantCulture, $"EUR{amount:0.00}"),
            "", // purpose code
            "", // structured reference
            Cut(payment.Remittance ?? invoice.Number, 140));
    }

    private static string Cut(string text, int length)
    {
        text = text.ReplaceLineEndings(" ").Trim();
        return text.Length <= length ? text : text[..length];
    }
}

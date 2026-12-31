namespace Klartext.Web;

/// <summary>What the invoice wants from you, in one sentence.</summary>
public static class Headline
{
    public static string For(Invoice invoice, Language say)
    {
        var amount = say.Money(Math.Abs(invoice.Totals.Payable), invoice.Currency);
        var seller = invoice.Payee ?? invoice.Seller.Name ?? "?";

        if (invoice.Totals.Payable == 0 && invoice.IsSelfBilled) return say["Es ist nichts mehr offen.", "There is nothing left to pay."];
        if (invoice.Totals.Payable == 0) return say[$"An {seller} ist nichts mehr zu zahlen.", $"There is nothing left to pay to {seller}."];
        if (invoice.IsSelfBilled)
        {
            var buyer = invoice.Buyer.Name ?? "?";
            if (invoice.IsCredit) return say[$"Du schuldest {buyer} {amount}.", $"You owe {buyer} {amount}."];
            return invoice.Due is { } day
                ? say[$"{buyer} zahlt dir {amount} bis zum {say.LongDate(day)}.", $"{buyer} pays you {amount} by {say.LongDate(day)}."]
                : say[$"{buyer} zahlt dir {amount}.", $"{buyer} pays you {amount}."];
        }
        if (invoice.IsCredit) return say[$"{seller} schreibt dir {amount} gut.", $"{seller} credits you {amount}."];
        if (invoice.Payment.IsDirectDebit) return say[$"{seller} bucht {amount} von deinem Konto ab.", $"{seller} will take {amount} from your account."];
        return invoice.Due is { } due
            ? say[$"Zahle {amount} bis zum {say.LongDate(due)} an {seller}.", $"Pay {amount} to {seller} by {say.LongDate(due)}."]
            : say[$"Zahle {amount} an {seller}.", $"Pay {amount} to {seller}."];
    }

    /// <summary>How much time is left and what paying early would save, or why to wait.</summary>
    public static string? Details(Invoice invoice, IReadOnlyList<Check> checks, Language say, DateOnly today)
    {
        if (checks.Any(c => !c.Passed && c.Kind is not (CheckKind.DeliveryDate or CheckKind.BuyerReference or CheckKind.SellerTaxId or CheckKind.SellerVatId)))
        {
            return say["Aber noch nicht gleich: Diese Rechnung enthält Fehler.", "But not just yet: there are mistakes in this invoice."];
        }
        if (invoice.IsCredit || invoice.IsSelfBilled || invoice.Totals.Payable == 0 || invoice.Payment.IsDirectDebit) return null;
        var sentences = new List<string>();

        if (invoice.Due is { } due)
        {
            sentences.Add((due.DayNumber - today.DayNumber) switch
            {
                0 => say["Das ist heute.", "That is today."],
                1 => say["Das ist morgen.", "That is tomorrow."],
                > 1 and var left => say[$"Das sind noch {left} Tage.", $"That is {left} days from now."],
                -1 => say["Das war gestern.", "That was yesterday."],
                var late => say[$"Das war vor {-late} Tagen.", $"That was {-late} days ago."],
            });
        }

        // the largest discount that can still be had
        if (invoice.Issued is { } issued
            && invoice.Payment.CashDiscounts.Where(d => issued.AddDays(d.Days) >= today).MaxBy(d => d.Percent) is { } discount)
        {
            var saved = Math.Round((discount.Base ?? invoice.Totals.Payable) * discount.Percent / 100, 2, MidpointRounding.AwayFromZero);
            var rest = say.Money(invoice.Totals.Payable - saved, invoice.Currency);
            var until = say.LongDate(issued.AddDays(discount.Days));
            sentences.Add(say[
                $"Wenn du bis zum {until} zahlst, sind es mit {say.Percent(discount.Percent)} Skonto nur {rest}.",
                $"If you pay by {until}, you get {say.Percent(discount.Percent)} off and pay only {rest}."]);
        }
        return sentences.Count == 0 ? null : string.Join(' ', sentences);
    }
}

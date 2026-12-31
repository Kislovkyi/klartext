namespace Klartext.Web;

public static class CheckText
{
    public static string For(Check check, Language say)
    {
        var expected = say.Amount(check.Expected ?? 0);
        var found = say.Amount(check.Found ?? 0);
        var instead = say[$"Hier steht {found}, richtig wären {expected}.", $"It says {found}, but it should be {expected}."];

        return (check.Kind, check.Passed) switch
        {
            (CheckKind.LineAmounts, true) => say["Menge mal Preis stimmt in jeder Position", "Quantity times price is right in every line"],
            (CheckKind.LineAmounts, false) => say[$"Position {check.Where} ist falsch ausgerechnet. {instead}", $"Line {check.Where} is miscalculated. {instead}"],
            (CheckKind.LineTotal, true) => say[$"Die Positionen ergeben {found}", $"The lines add up to {found}"],
            (CheckKind.LineTotal, false) => say[$"Die Summe der Positionen stimmt nicht. {instead}", $"The lines do not add up. {instead}"],
            (CheckKind.AdjustmentTotals, true) => say["Die Summen der Rabatte und Zuschläge stimmen", "The totals of discounts and surcharges are right"],
            (CheckKind.AdjustmentTotals, false) => say[$"Die Summe der Rabatte oder Zuschläge stimmt nicht. {instead}", $"The total of discounts or surcharges is wrong. {instead}"],
            (CheckKind.NetTotal, true) => say["Rabatte und Zuschläge sind richtig verrechnet", "Discounts and surcharges are included correctly"],
            (CheckKind.NetTotal, false) => say[$"Der Nettobetrag stimmt nicht. {instead}", $"The net amount is wrong. {instead}"],
            (CheckKind.TaxBases, true) => say["Jede Position hat den passenden Steuersatz", "Every line is taxed at the rate it names"],
            (CheckKind.TaxBases, false) when check.Found == 0 => say[
                $"Positionen über {expected} haben den Steuersatz {check.Where} %, aber in der Summe der Umsatzsteuer kommt er nicht vor.",
                $"Lines worth {expected} are taxed at {check.Where}%, but this rate is missing in the VAT of the invoice."],
            (CheckKind.TaxBases, false) => say[$"Zum Steuersatz {check.Where} % gehören andere Positionen. {instead}", $"The lines taxed at {check.Where}% do not match. {instead}"],
            (CheckKind.TaxAmounts, true) => say["Die Umsatzsteuer ist richtig berechnet", "The VAT is calculated correctly"],
            (CheckKind.TaxAmounts, false) when check.Where is null => say[$"Die Summe der Umsatzsteuer stimmt nicht. {instead}", $"The total VAT is wrong. {instead}"],
            (CheckKind.TaxAmounts, false) => say[$"Die {check.Where} % Umsatzsteuer sind falsch berechnet. {instead}", $"The {check.Where}% VAT is miscalculated. {instead}"],
            (CheckKind.GrossTotal, true) => say["Netto und Steuer ergeben den Gesamtbetrag", "Net and VAT add up to the total"],
            (CheckKind.GrossTotal, false) => say[$"Der Gesamtbetrag stimmt nicht. {instead}", $"The total is wrong. {instead}"],
            (CheckKind.Payable, true) => say["Der Zahlbetrag passt zum Gesamtbetrag", "The amount to pay matches the total"],
            (CheckKind.Payable, false) => say[$"Der Zahlbetrag stimmt nicht. {instead}", $"The amount to pay is wrong. {instead}"],
            (CheckKind.Iban, true) => say["Die Prüfziffer der IBAN stimmt", "The check digits of the IBAN are right"],
            (CheckKind.Iban, false) => say["Die IBAN enthält einen Tippfehler. Frag nach, bevor du überweist.", "There is a typo in the IBAN. Ask before you transfer anything."],
            (CheckKind.SellerTaxId, true) => say["Der Verkäufer nennt seine Steuernummer oder USt-IdNr.", "The seller names a tax number or VAT ID"],
            (CheckKind.SellerTaxId, false) => say["Steuernummer und USt-IdNr. des Verkäufers fehlen.", "The seller names neither a tax number nor a VAT ID."],
            (CheckKind.SellerVatId, true) when VatId.IsGerman(check.Where ?? "") => say["Die Prüfziffer der USt-IdNr. stimmt", "The check digit of the VAT ID is right"],
            (CheckKind.SellerVatId, true) => say["Die USt-IdNr. ist so aufgebaut wie in ihrem Land üblich", "The VAT ID has the form that its country uses"],
            (CheckKind.SellerVatId, false) => say[
                $"Die USt-IdNr. des Verkäufers kann nicht stimmen: {check.Where}. Bitte um eine berichtigte Rechnung, sonst ist dein Vorsteuerabzug in Gefahr.",
                $"The VAT ID of the seller cannot be right: {check.Where}. Ask for a corrected invoice, or you may not get the VAT back."],
            (CheckKind.DeliveryDate, true) => say["Der Zeitpunkt der Leistung steht dabei", "It says when the work was done"],
            (CheckKind.DeliveryDate, false) => say["Es steht nicht dabei, wann geliefert oder geleistet wurde.", "It does not say when the goods or services were delivered."],
            (CheckKind.BuyerReference, true) => say["Die Referenz des Käufers ist da", "The buyer reference is there"],
            (CheckKind.BuyerReference, false) => say["Die Referenz des Käufers fehlt. In einer XRechnung ist sie Pflicht.", "The buyer reference is missing. XRechnung requires one."],
            _ => check.Kind.ToString(),
        };
    }
}

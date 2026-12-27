using System.Globalization;
using Klartext.Reading;

namespace Klartext.Web;

/// <summary>Everything that differs between German and English, including how numbers and dates are written.</summary>
public sealed class Language
{
    public static readonly Language German = new("de", ",", ".", ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"]);
    public static readonly Language English = new("en", ".", ",", ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"]);

    private readonly NumberFormatInfo numbers;
    private readonly string[] months;

    private Language(string code, string point, string group, string[] months)
    {
        Code = code;
        this.months = months;
        numbers = new NumberFormatInfo { NumberDecimalSeparator = point, NumberGroupSeparator = group, NegativeSign = "−" };
    }

    public string Code { get; }
    private bool De => this == German;

    /// <summary>Picks the text for this language. Both are side by side, so neither is forgotten.</summary>
    public string this[string german, string english] => De ? german : english;

    public string Amount(decimal value) => value.ToString("#,##0.00", numbers);

    /// <summary>Unit prices can have more than two decimals.</summary>
    public string Price(decimal value) => value.ToString("#,##0.00####", numbers);

    public string Number(decimal value) => value.ToString("#,##0.####", numbers);

    public string Percent(decimal value) => De ? $"{Number(value)} %" : $"{Number(value)}%";

    public string Money(decimal value, string currency)
    {
        var symbol = currency switch { "EUR" => "€", "USD" => "$", "GBP" => "£", _ => currency };
        if (De || symbol.Length > 1) return $"{Amount(value)} {symbol}";
        return value < 0 ? $"−{symbol}{Amount(-value)}" : $"{symbol}{Amount(value)}";
    }

    public string LongDate(DateOnly date) => De ? $"{date.Day}. {months[date.Month - 1]} {date.Year}" : $"{date.Day} {months[date.Month - 1]} {date.Year}";

    public string ShortDate(DateOnly date) => De ? $"{date.Day:00}.{date.Month:00}.{date.Year}" : $"{date.Day} {months[date.Month - 1][..3]} {date.Year}";

    public string Span(Period period) => (period.From, period.To) switch
    {
        ({ } from, { } to) => $"{ShortDate(from)} {this["bis", "to"]} {ShortDate(to)}",
        ({ } from, null) => $"{this["ab", "from"]} {ShortDate(from)}",
        (null, { } to) => $"{this["bis", "until"]} {ShortDate(to)}",
        _ => "",
    };

    public string Country(string code) => Countries.TryGetValue(code, out var name) ? this[name.German, name.English] : code;

    /// <summary>Codes from UN/ECE Recommendation 20 and 21 that show up on everyday invoices.</summary>
    public string Unit(string? code) => code is not null && Units.TryGetValue(code, out var name) ? this[name.German, name.English] : code ?? "";

    public string DocumentName(string typeCode) => typeCode switch
    {
        "261" => this["Storno einer Gutschrift", "Self-billed credit note"],
        "81" or "83" or "262" or "296" or "308" or "381" or "396" or "420" or "458" or "532" => this["Gutschrift", "Credit note"],
        "384" => this["Korrekturrechnung", "Corrected invoice"],
        "326" => this["Teilrechnung", "Partial invoice"],
        "386" => this["Vorauszahlungsrechnung", "Prepayment invoice"],
        "389" => this["Gutschrift im Abrechnungsverfahren", "Self-billed invoice"],
        "875" => this["Abschlagsrechnung", "Partial construction invoice"],
        "876" => this["Teilschlussrechnung", "Partial final construction invoice"],
        "877" => this["Schlussrechnung", "Final construction invoice"],
        _ => this["Rechnung", "Invoice"],
    };

    public string Tax(string? category, decimal? rate) => category switch
    {
        "AE" => this["Steuerschuldnerschaft des Leistungsempfängers", "Reverse charge, you owe the VAT"],
        "K" => this["Innergemeinschaftliche Lieferung", "Supply within the EU"],
        "G" => this["Steuerfreie Ausfuhr", "Export outside of the EU"],
        "E" => this["Steuerfrei", "Exempt from VAT"],
        "O" => this["Nicht steuerbar", "Not subject to VAT"],
        _ => this[$"{Percent(rate ?? 0)} Umsatzsteuer", $"{Percent(rate ?? 0)} VAT"],
    };

    public string Reference(ReferenceKind kind) => kind switch
    {
        ReferenceKind.Order => this["Ihre Bestellung", "Your order"],
        ReferenceKind.SalesOrder => this["Auftrag", "Sales order"],
        ReferenceKind.Contract => this["Vertrag", "Contract"],
        ReferenceKind.Project => this["Projekt", "Project"],
        ReferenceKind.DeliveryNote => this["Lieferschein", "Delivery note"],
        _ => this["Zu Rechnung", "Refers to invoice"],
    };

    public string Explain(Problem problem) => problem switch
    {
        Problem.PdfWithoutXml => this[
            "In dieser PDF steckt keine E-Rechnung. Sie zeigt nur, wie eine Rechnung aussieht. Seit 2025 zählt das nicht mehr als E-Rechnung.",
            "There is no e-invoice in this PDF. It only shows what an invoice looks like, which has not counted as an e-invoice since 2025."],
        Problem.EncryptedPdf => this[
            "Diese PDF ist mit einem Passwort geschützt. Speichere sie ohne Passwort und öffne sie noch einmal.",
            "This PDF is locked with a password. Save it without one and open it again."],
        Problem.OutdatedZugferd => this[
            "Das ist ZUGFeRD 1 aus dem Jahr 2014. Bitte den Absender um eine aktuelle E-Rechnung.",
            "This is ZUGFeRD 1 from 2014. Ask the sender for a current e-invoice."],
        Problem.BrokenXml => this[
            "Diese Datei ist beschädigt. Lade sie noch einmal herunter oder bitte den Absender um eine neue.",
            "This file is damaged. Download it again or ask the sender for a new one."],
        _ => this[
            "Das ist keine E-Rechnung. Gebraucht wird eine XML-Datei (XRechnung) oder eine PDF mit eingebetteter Rechnung (ZUGFeRD).",
            "This is not an e-invoice. It takes an XML file (XRechnung) or a PDF with an invoice inside (ZUGFeRD)."],
    };

    private static readonly Dictionary<string, (string German, string English)> Units = new()
    {
        ["C62"] = ("Stk.", "pcs"), ["H87"] = ("Stk.", "pcs"), ["EA"] = ("Stk.", "pcs"), ["NAR"] = ("Stk.", "pcs"), ["XPP"] = ("Stk.", "pcs"),
        ["LS"] = ("pauschal", "flat"), ["SET"] = ("Set", "set"), ["PR"] = ("Paar", "pairs"), ["P1"] = ("%", "%"),
        ["SEC"] = ("Sek.", "s"), ["MIN"] = ("Min.", "min"), ["HUR"] = ("Std.", "h"), ["DAY"] = ("Tage", "days"), ["WEE"] = ("Wochen", "weeks"),
        ["MON"] = ("Monate", "months"), ["ANN"] = ("Jahre", "years"),
        ["GRM"] = ("g", "g"), ["KGM"] = ("kg", "kg"), ["TNE"] = ("t", "t"),
        ["MMT"] = ("mm", "mm"), ["CMT"] = ("cm", "cm"), ["MTR"] = ("m", "m"), ["KMT"] = ("km", "km"), ["KTM"] = ("km", "km"),
        ["MTK"] = ("m²", "m²"), ["MTQ"] = ("m³", "m³"), ["MLT"] = ("ml", "ml"), ["LTR"] = ("l", "l"),
        ["KWH"] = ("kWh", "kWh"), ["KWT"] = ("kW", "kW"),
        ["XBX"] = ("Kisten", "boxes"), ["XCT"] = ("Kartons", "cartons"), ["XPK"] = ("Pakete", "packs"), ["XPX"] = ("Paletten", "pallets"),
        ["XBG"] = ("Beutel", "bags"), ["XRO"] = ("Rollen", "rolls"),
    };

    private static readonly Dictionary<string, (string German, string English)> Countries = new()
    {
        ["DE"] = ("Deutschland", "Germany"), ["AT"] = ("Österreich", "Austria"), ["CH"] = ("Schweiz", "Switzerland"), ["FR"] = ("Frankreich", "France"),
        ["NL"] = ("Niederlande", "Netherlands"), ["BE"] = ("Belgien", "Belgium"), ["LU"] = ("Luxemburg", "Luxembourg"), ["PL"] = ("Polen", "Poland"),
        ["CZ"] = ("Tschechien", "Czechia"), ["DK"] = ("Dänemark", "Denmark"), ["IT"] = ("Italien", "Italy"), ["ES"] = ("Spanien", "Spain"),
        ["IE"] = ("Irland", "Ireland"), ["SE"] = ("Schweden", "Sweden"), ["GB"] = ("Vereinigtes Königreich", "United Kingdom"), ["US"] = ("USA", "USA"),
        ["UA"] = ("Ukraine", "Ukraine"),
    };
}

using System.Text;

namespace Klartext.Web;

/// <summary>The lines as a table for Excel. German Excel expects semicolons and decimal commas.</summary>
public static class LinesCsv
{
    public static byte[] Write(Invoice invoice, Language say)
    {
        var text = new StringBuilder();
        var separator = say == Language.German ? ';' : ',';
        Row(say["Position", "Line"], say["Artikel", "Article"], say["Bezeichnung", "Name"], say["Menge", "Quantity"], say["Einheit", "Unit"],
            say["Einzelpreis", "Unit price"], say["Steuersatz", "VAT rate"], say["Netto", "Net"]);
        foreach (var line in invoice.Lines)
        {
            Row(line.Id, line.ArticleNumber, line.Name, Plain(line.Quantity), say.Unit(line.Unit), Plain(line.Price / line.PriceQuantity), Plain(line.TaxRate ?? 0), Plain(line.Net));
        }
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];

        void Row(params string?[] cells) => text.AppendJoin(separator, cells.Select(c => Quote(c, separator))).Append("\r\n");

        string Plain(decimal number)
        {
            var plain = number.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            return say == Language.German ? plain.Replace('.', ',') : plain;
        }
    }

    private static string Quote(string? cell, char separator)
    {
        cell = (cell ?? "").ReplaceLineEndings(" ").Trim();
        // a cell that starts like a formula would be run by Excel
        if (cell.Length > 1 && cell[0] is '=' or '+' or '@' || (cell.StartsWith('-') && !decimal.TryParse(cell.Replace(',', '.'), out _))) cell = "'" + cell;
        return cell.AsSpan().IndexOfAny(separator, '"') < 0 ? cell : $"\"{cell.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}

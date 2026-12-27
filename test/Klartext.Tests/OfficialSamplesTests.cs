using System.Collections;
using System.Reflection;
using Klartext.Reading;

namespace Klartext.Tests;

/// <summary>
/// The XRechnung test suite of KoSIT, the office that maintains the format. It has most invoices
/// twice, once in UBL and once in CII, so the two readers can be checked against each other.
/// </summary>
public class OfficialSamplesTests
{
    internal static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Samples");

    public static TheoryData<string> All => [.. Directory.EnumerateFiles(Folder, "*.xml").Select(f => Path.GetFileName(f)).Order()];

    public static TheoryData<string> Pairs => [.. Directory.EnumerateFiles(Folder, "*_ubl.xml")
        .Select(f => Path.GetFileName(f).Replace("_ubl.xml", "", StringComparison.Ordinal))
        .Where(name => File.Exists(Path.Combine(Folder, name + "_uncefact.xml")))
        .Order()];

    private static Invoice Read(string file) => InvoiceFile.Read(File.ReadAllBytes(Path.Combine(Folder, file))).Invoice;

    [Theory]
    [MemberData(nameof(All))]
    public void Reads_the_essentials(string file)
    {
        var invoice = Read(file);

        Assert.NotEmpty(invoice.Number);
        Assert.NotNull(invoice.Issued);
        Assert.NotNull(invoice.Seller.Name);
        Assert.NotNull(invoice.Buyer.Name);
        Assert.NotEmpty(invoice.Lines);
        Assert.NotEmpty(invoice.Taxes);
        Assert.NotNull(invoice.Payment.MeansCode);
        Assert.All(invoice.Lines, l => Assert.NotNull(l.Name));
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Finds_nothing_wrong_with_the_amounts(string file)
    {
        CheckKind[] amounts = [CheckKind.LineAmounts, CheckKind.LineTotal, CheckKind.NetTotal, CheckKind.TaxBases, CheckKind.TaxAmounts, CheckKind.GrossTotal, CheckKind.Payable];

        var failed = Checks.Run(Read(file)).Where(c => amounts.Contains(c.Kind) && !c.Passed);

        Assert.Empty(failed);
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Ubl_and_cii_say_the_same(string name)
    {
        var ubl = Read(name + "_ubl.xml");
        var cii = Read(name + "_uncefact.xml");

        // UBL cannot name a sales order without an order, so the suite puts a dummy there
        ubl = ubl with { References = [.. ubl.References.Where(r => r.Id != "Dummywert")] };

        var known = DifferentInTheSuite.GetValueOrDefault(name, []);
        Assert.All(Differences(ubl, cii, ""), d => Assert.Contains(known, k => d.StartsWith(k, StringComparison.Ordinal)));
    }

    /// <summary>Pairs where the two files themselves contain different data.</summary>
    private static readonly Dictionary<string, string[]> DifferentInTheSuite = new()
    {
        ["01.01_comprehensive_test"] = ["/References", "/Buyer/Name", "/Buyer/TradingName"],
        ["01.02_comprehensive_test"] = ["/Buyer/Name", "/Buyer/TradingName"],
        ["01.03_comprehensive_test"] = ["/Buyer/Name", "/Buyer/TradingName", "/Seller/Contact"],
        ["01.04_comprehensive_test"] = ["/Buyer/Name", "/Buyer/TradingName", "/Seller/Contact"],
        ["01.20a-INVOICE"] = ["/Seller/Street", "/Seller/City"],
        ["01.21a-INVOICE"] = ["/Seller/VatId", "/Taxes/0/ExemptionReason"],
        ["02.01a-cvd_INVOICE"] = ["/Lines/0/Description", "/Lines/0/Details"],
        ["03.06a-INVOICE"] = ["/Seller/PostCode", "/Seller/City", "/Buyer/PostCode", "/Buyer/City"], // swapped in the UBL file
    };

    private static IEnumerable<string> Differences(object? a, object? b, string path)
    {
        if (path is "/Syntax" or "/Guideline") yield break;
        if (a is IEnumerable x and not string && b is IEnumerable y)
        {
            var (left, right) = (x.Cast<object>().ToList(), y.Cast<object>().ToList());
            if (left.Count != right.Count) yield return $"{path}: {left.Count} and {right.Count} items";
            foreach (var difference in left.Zip(right).SelectMany((pair, i) => Differences(pair.First, pair.Second, $"{path}/{i}"))) yield return difference;
        }
        else if (a is not null && b is not null && a.GetType() is { IsClass: true } type && type.Namespace == "Klartext")
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                foreach (var difference in Differences(property.GetValue(a), property.GetValue(b), $"{path}/{property.Name}")) yield return difference;
            }
        }
        else if (!Equals(a, b))
        {
            yield return $"{path}: {a ?? "nothing"} and {b ?? "nothing"}";
        }
    }
}

using Klartext.Reading;
using Klartext.Web;

namespace Klartext.Tests;

/// <summary>The two invented invoices that the page offers to somebody who has none at hand.</summary>
public class ExamplesTests
{
    private static IEnumerable<CheckKind> Mistakes(string example)
    {
        using var resource = typeof(App).Assembly.GetManifestResourceStream(example)!;
        using var content = new MemoryStream();
        resource.CopyTo(content);
        return Checks.Run(InvoiceFile.Read(content.ToArray()).Invoice).Where(c => !c.Passed).Select(c => c.Kind);
    }

    [Fact]
    public void One_is_correct() => Assert.Empty(Mistakes("example"));

    [Fact]
    public void The_other_has_the_two_mistakes_that_the_readme_shows() => Assert.Equal([CheckKind.TaxAmounts, CheckKind.Iban], Mistakes("mistakes"));
}

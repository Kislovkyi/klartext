# klartext

Open a German e-invoice and read it like a letter.

<a href="https://kislovkyi.github.io/klartext/#example"><picture>
  <source media="(prefers-reduced-motion: reduce) and (prefers-color-scheme: dark)" srcset="docs/images/cover-dark.png">
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/cover-light.png">
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/cover-dark.webp">
  <img src="docs/images/cover-light.webp" alt="The XML of an invoice next to the letter that klartext makes of it. The fields light up on both sides, one after the other." width="100%">
</picture></a>

**[Try it in your browser](https://kislovkyi.github.io/klartext/)** or open [an invented invoice](https://kislovkyi.github.io/klartext/#example) and [one with mistakes](https://kislovkyi.github.io/klartext/#mistakes).

Since 2025 every business in Germany has to accept e-invoices from other businesses, and from January 2027 the larger ones have to send them. So people who used to get a letter now get this:

```xml
<ram:SpecifiedTradeSettlementHeaderMonetarySummation>
  <ram:LineTotalAmount>634.40</ram:LineTotalAmount>
  <ram:AllowanceTotalAmount>19.94</ram:AllowanceTotalAmount>
  …
```

*Klartext* is German for saying it plainly. Drop the file in and the first line tells you who wants how much by when. Below it is the invoice as a proper letter, in German or English.

![The app says "Pay €685.74 to Rösterei Kranich GmbH by 14 January 2027" above the invoice, with a list of checks next to it](docs/images/invoice.png)

- Reads **XRechnung** in both of its XML formats and **ZUGFeRD / Factur-X**, where the XML hides inside of a PDF
- Calculates everything again and points at what is wrong
- Fills in the bank transfer, with a GiroCode to scan and fields to copy
- Finds discounts for early payment and tells you the date and the amount
- Prints like a letter, exports the lines for Excel, opens attachments

It runs completely in your browser. Invoices are nobody else's business, so there is no server to send them to.

## When something is off

![The same invoice with a wrong VAT amount and a typo in the IBAN. The app says "But not just yet" and explains both mistakes.](docs/images/mistakes.png)

This is not a validator. Whether a file follows all the rules of XRechnung is what the [official tool of KoSIT](https://github.com/itplr-kosit/validator) is for. klartext does what a careful bookkeeper would do before paying: multiply, add up, compare, check the digits of the IBAN and of the seller's VAT ID. A German VAT ID has a check digit, for the rest of the EU klartext compares [the form](test/Klartext.Tests/VatIdTests.cs). Whether the number belongs to the seller only [VIES](https://ec.europa.eu/taxation_customs/vies/) knows.

## Run it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project src/Klartext.Web
```

Add `#example` or `#mistakes` to the address to open one of the invented invoices from the screenshots.

## How it works

```
src/Klartext.Core   reading, checking, payment code. No dependencies.
src/Klartext.Web    Blazor WebAssembly, one page, plain CSS
test/               the official samples, and what could be wrong with them
```

**Two formats, one model.** UBL and CII share nothing but their meaning. [`UblReader`](src/Klartext.Core/Reading/UblReader.cs) and [`CiiReader`](src/Klartext.Core/Reading/CiiReader.cs) both turn into the same [`Invoice`](src/Klartext.Core/Invoice.cs), and nothing after that knows which one it was.

**The readers test each other.** KoSIT publishes a test suite with 86 files, 40 invoices in both formats and six in one. The tests read each pair and compare everything, field by field, so a value that one reader puts in the wrong place shows up at once. It also turned up eight pairs in the suite [that do not match each other](test/Klartext.Tests/OfficialSamplesTests.cs).

**Every mistake is made once.** [`MistakesTests`](test/Klartext.Tests/MistakesTests.cs) takes each of these 86 files, makes one amount in it wrong by a euro, and expects a check to fail. Then the next amount, and so on, through all of them. It does the same with every tax rate that could be missing.

**PDFs without a PDF library.** The attachment in a ZUGFeRD file is an ordinary compressed stream. [`PdfAttachment`](src/Klartext.Core/Reading/PdfAttachment.cs) does not follow the structure of the document, it looks at every stream and takes the one that is an invoice. That is a hundred lines instead of a dependency, tested with a PDF that three other libraries have made and changed.

**Files from strangers.** Invoices come by email from people nobody knows. No DTDs, no external entities, limits for nesting, numbers and inflated streams, and cells that Excel would run as a formula are defused in the export. [300 random files](test/Klartext.Tests/StrangersTests.cs) with missing, doubled and poisoned elements make sure that a broken invoice gets an answer and not a broken page.

## License

[MIT](LICENSE). The sample invoices in `test/Klartext.Tests/Samples` are from KoSIT under Apache 2.0, the typeface Barlow is under the [Open Font License](src/Klartext.Web/wwwroot/fonts/OFL.txt).

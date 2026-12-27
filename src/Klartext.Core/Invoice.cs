namespace Klartext;

/// <summary>
/// An invoice in the terms of EN 16931, the European standard behind every German e-invoice.
/// UBL and CII are two spellings of it, so everything after the reader only knows this model.
/// The numbers in the comments are the business terms of the standard.
/// </summary>
public sealed record Invoice
{
    public required Syntax Syntax { get; init; }

    /// <summary>BT-24, the rules the invoice claims to follow.</summary>
    public string? Guideline { get; init; }

    /// <summary>BT-1</summary>
    public required string Number { get; init; }

    /// <summary>BT-3 from the list UNTDID 1001, e.g. 380 for an invoice and 381 for a credit note.</summary>
    public string TypeCode { get; init; } = "380";

    /// <summary>BT-2</summary>
    public DateOnly? Issued { get; init; }

    /// <summary>BT-9</summary>
    public DateOnly? Due { get; init; }

    /// <summary>BT-72</summary>
    public DateOnly? Delivered { get; init; }

    /// <summary>BG-14</summary>
    public Period? Period { get; init; }

    /// <summary>BT-5</summary>
    public string Currency { get; init; } = "EUR";

    /// <summary>BT-10. Public buyers in Germany route invoices by it and call it Leitweg-ID.</summary>
    public string? BuyerReference { get; init; }

    public IReadOnlyList<Reference> References { get; init; } = [];
    public IReadOnlyList<string> Notes { get; init; } = [];

    public Party Seller { get; init; } = new();
    public Party Buyer { get; init; } = new();

    /// <summary>BG-10, when the money goes to someone else than the seller.</summary>
    public string? Payee { get; init; }

    /// <summary>BG-13</summary>
    public Party? DeliveredTo { get; init; }

    public Payment Payment { get; init; } = new();
    public IReadOnlyList<Line> Lines { get; init; } = [];

    /// <summary>BG-20 and BG-21, discounts and surcharges on the whole invoice.</summary>
    public IReadOnlyList<Adjustment> Adjustments { get; init; } = [];

    /// <summary>BG-23</summary>
    public IReadOnlyList<TaxGroup> Taxes { get; init; } = [];

    public Totals Totals { get; init; } = new();

    /// <summary>
    /// The seller owes the buyer. A credit note says so with its type and usually has positive amounts,
    /// an ordinary invoice can still end below zero. These are all types that EN 16931 allows for one.
    /// </summary>
    public bool IsCredit =>
        TypeCode is "81" or "83" or "261" or "262" or "296" or "308" or "381" or "396" or "420" or "458" or "532" || Totals.Payable < 0;

    /// <summary>
    /// Written by the buyer in the name of the seller, which is common for commissions and in farming.
    /// So whoever gets such a file is the seller and not the one who pays.
    /// </summary>
    public bool IsSelfBilled => TypeCode is "261" or "389" or "527";

    /// <summary>
    /// The two smallest profiles of ZUGFeRD and Factur-X only have totals. In Germany they do not even
    /// count as an invoice, they go along with a PDF that is one.
    /// </summary>
    public bool IsSummary =>
        Guideline is { } rules && (rules.EndsWith(":minimum", StringComparison.OrdinalIgnoreCase) || rules.EndsWith(":basicwl", StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<Attachment> Attachments { get; init; } = [];
}

public enum Syntax
{
    /// <summary>OASIS Universal Business Language</summary>
    Ubl,

    /// <summary>UN/CEFACT Cross Industry Invoice, also the XML inside of ZUGFeRD and Factur-X</summary>
    Cii,
}

public sealed record Period(DateOnly? From, DateOnly? To);

public enum ReferenceKind
{
    Order,
    SalesOrder,
    Contract,
    Project,
    Invoice,
    DeliveryNote,
}

public sealed record Reference(ReferenceKind Kind, string Id, DateOnly? Date = null);

public sealed record Party
{
    public string? Name { get; init; }
    public string? TradingName { get; init; }
    public IReadOnlyList<string> Street { get; init; } = [];
    public string? PostCode { get; init; }
    public string? City { get; init; }
    public string? Region { get; init; }
    public string? Country { get; init; }
    public string? Contact { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }

    /// <summary>BT-31, Umsatzsteuer-Identifikationsnummer</summary>
    public string? VatId { get; init; }

    /// <summary>BT-32, Steuernummer</summary>
    public string? TaxNumber { get; init; }

    /// <summary>BT-30, usually the entry in the commercial register</summary>
    public string? RegisterId { get; init; }

    /// <summary>BT-33, free text such as managing directors</summary>
    public string? LegalText { get; init; }
}

public sealed record Payment
{
    /// <summary>BT-81 from the list UNTDID 4461, e.g. 58 for a SEPA transfer and 59 for direct debit</summary>
    public string? MeansCode { get; init; }

    public string? Iban { get; init; }
    public string? Bic { get; init; }
    public string? AccountName { get; init; }

    /// <summary>BT-83, what the payer should write into the transfer</summary>
    public string? Remittance { get; init; }

    /// <summary>BT-89</summary>
    public string? Mandate { get; init; }

    /// <summary>BT-91, the account that is debited</summary>
    public string? DebitedIban { get; init; }

    /// <summary>BT-20, without the discounts that could be read from it</summary>
    public string? Terms { get; init; }

    /// <summary>Discounts for paying early, "Skonto"</summary>
    public IReadOnlyList<CashDiscount> CashDiscounts { get; init; } = [];

    public bool IsTransfer => MeansCode is "30" or "42" or "58";
    public bool IsDirectDebit => MeansCode is "49" or "59";
}

/// <param name="Base">The amount the discount refers to if it is not the whole invoice.</param>
public sealed record CashDiscount(int Days, decimal Percent, decimal? Base = null);

public sealed record Line
{
    public string? Id { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public IReadOnlyList<string> Notes { get; init; } = [];
    public string? ArticleNumber { get; init; }
    public decimal Quantity { get; init; }

    /// <summary>BT-130 from UN/ECE Recommendation 20 and 21, e.g. HUR for hours</summary>
    public string? Unit { get; init; }

    /// <summary>BT-146</summary>
    public decimal Price { get; init; }

    /// <summary>BT-149, how many units the price is for</summary>
    public decimal PriceQuantity { get; init; } = 1;

    /// <summary>BT-131</summary>
    public decimal Net { get; init; }

    public string? TaxCategory { get; init; }
    public decimal? TaxRate { get; init; }
    public Period? Period { get; init; }
    public IReadOnlyList<Adjustment> Adjustments { get; init; } = [];
    public IReadOnlyList<Detail> Details { get; init; } = [];

    /// <summary>Sub-lines from the XRechnung extension. Their amounts are already part of this line.</summary>
    public IReadOnlyList<Line> Parts { get; init; } = [];
}

public sealed record Detail(string Name, string Value);

/// <param name="Amount">Always positive. <paramref name="IsCharge"/> says in which direction it goes.</param>
public sealed record Adjustment(bool IsCharge, decimal Amount, string? Reason, decimal? Percent, string? TaxCategory = null, decimal? TaxRate = null)
{
    public decimal Effect => IsCharge ? Amount : -Amount;
}

/// <param name="Category">S for the normal rates, AE for reverse charge, E for exempt, and so on (UNCL 5305).</param>
public sealed record TaxGroup(string? Category, decimal? Rate, decimal Base, decimal Amount, string? ExemptionReason);

public sealed record Totals
{
    /// <summary>BT-106</summary>
    public decimal Lines { get; init; }

    /// <summary>BT-107</summary>
    public decimal Allowances { get; init; }

    /// <summary>BT-108</summary>
    public decimal Charges { get; init; }

    /// <summary>BT-109</summary>
    public decimal Net { get; init; }

    /// <summary>BT-110</summary>
    public decimal Tax { get; init; }

    /// <summary>BT-112</summary>
    public decimal Gross { get; init; }

    /// <summary>BT-113</summary>
    public decimal Prepaid { get; init; }

    /// <summary>BT-114</summary>
    public decimal Rounding { get; init; }

    /// <summary>BT-DEX-002, money collected for third parties (XRechnung extension)</summary>
    public decimal ForOthers { get; init; }

    /// <summary>BT-115</summary>
    public decimal Payable { get; init; }
}

public sealed record Attachment(string Name, string? Description, string? MediaType, byte[]? Content, string? Url);

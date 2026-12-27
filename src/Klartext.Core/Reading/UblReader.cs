using System.Xml.Linq;

namespace Klartext.Reading;

/// <summary>Reads invoices and credit notes in OASIS UBL 2.1.</summary>
internal static class UblReader
{
    public static Invoice Read(XElement root)
    {
        var currency = root.Text("DocumentCurrencyCode") ?? "EUR";
        var means = root.At("PaymentMeans");
        var terms = PaymentTerms.Read(root.Texts("PaymentTerms/Note"));

        // a second TaxTotal repeats the tax in the currency of the tax office
        var tax = root.All("TaxTotal").FirstOrDefault(t => t.At("TaxAmount").Attr("currencyID") == currency) ?? root.At("TaxTotal");
        var totals = root.At("LegalMonetaryTotal");
        var delivery = root.At("Delivery");

        return new Invoice
        {
            Syntax = Syntax.Ubl,
            Guideline = root.Text("CustomizationID"),
            Number = root.Text("ID") ?? "",
            TypeCode = root.Text("InvoiceTypeCode") ?? root.Text("CreditNoteTypeCode") ?? (root.Name.LocalName == "CreditNote" ? "381" : "380"),
            Issued = root.Date("IssueDate"),
            Due = root.Date("DueDate") ?? means.Date("PaymentDueDate"),
            Delivered = delivery.Date("ActualDeliveryDate"),
            Period = ReadPeriod(root),
            Currency = currency,
            BuyerReference = root.Text("BuyerReference"),
            References = [.. ReadReferences(root)],
            Notes = [.. root.Texts("Note").Select(WithoutSubjectCode)],
            Seller = ReadParty(root.At("AccountingSupplierParty/Party")),
            Buyer = ReadParty(root.At("AccountingCustomerParty/Party")),
            Payee = root.Text("PayeeParty/PartyName/Name"),
            DeliveredTo = delivery.At("DeliveryLocation/Address") is { } address
                ? ReadAddress(address) with { Name = delivery.Text("DeliveryParty/PartyName/Name") }
                : null,
            Payment = new Payment
            {
                MeansCode = means.Text("PaymentMeansCode"),
                Iban = means.Text("PayeeFinancialAccount/ID"),
                Bic = means.Text("PayeeFinancialAccount/FinancialInstitutionBranch/ID"),
                AccountName = means.Text("PayeeFinancialAccount/Name"),
                Remittance = means.Text("PaymentID"),
                Mandate = means.Text("PaymentMandate/ID"),
                DebitedIban = means.Text("PaymentMandate/PayerFinancialAccount/ID"),
                Terms = terms.Text,
                CashDiscounts = terms.Discounts,
            },
            Lines = [.. root.Elements().Where(e => e.Name.LocalName is "InvoiceLine" or "CreditNoteLine").Select(l => ReadLine(l, 0))],
            Adjustments = [.. root.All("AllowanceCharge").Select(ReadAdjustment)],
            Taxes = [.. tax.All("TaxSubtotal").Select(ReadTax)],
            Totals = new Totals
            {
                Lines = totals.Amount("LineExtensionAmount"),
                Allowances = totals.Amount("AllowanceTotalAmount"),
                Charges = totals.Amount("ChargeTotalAmount"),
                Net = totals.Amount("TaxExclusiveAmount"),
                Tax = tax.Amount("TaxAmount"),
                Gross = totals.Amount("TaxInclusiveAmount"),
                Prepaid = totals.Amount("PrepaidAmount"),
                Rounding = totals.Amount("PayableRoundingAmount"),
                ForOthers = root.All("PrepaidPayment").Sum(p => p.Amount("PaidAmount")),
                Payable = totals.Amount("PayableAmount"),
            },
            Attachments = [.. root.All("AdditionalDocumentReference").Where(d => d.At("Attachment") is not null).Select(ReadAttachment)],
        };
    }

    private static IEnumerable<Reference> ReadReferences(XElement root)
    {
        if (root.Text("OrderReference/ID") is { } order) yield return new(ReferenceKind.Order, order);
        if (root.Text("OrderReference/SalesOrderID") is { } sales) yield return new(ReferenceKind.SalesOrder, sales);
        if (root.Text("ContractDocumentReference/ID") is { } contract) yield return new(ReferenceKind.Contract, contract);
        if (root.Text("ProjectReference/ID") is { } project) yield return new(ReferenceKind.Project, project);
        if (root.Text("DespatchDocumentReference/ID") is { } note) yield return new(ReferenceKind.DeliveryNote, note);
        foreach (var earlier in root.All("BillingReference/InvoiceDocumentReference"))
        {
            if (earlier.Text("ID") is { } id) yield return new(ReferenceKind.Invoice, id, earlier.Date("IssueDate"));
        }
    }

    private static Party ReadParty(XElement? party)
    {
        var legal = party.At("PartyLegalEntity");
        var trading = party.Text("PartyName/Name");
        var name = legal.Text("RegistrationName") ?? trading;
        var schemes = party.All("PartyTaxScheme").ToLookup(s => s.Text("TaxScheme/ID") == "VAT", s => s.Text("CompanyID"));
        return ReadAddress(party.At("PostalAddress")) with
        {
            Name = name,
            TradingName = trading == name ? null : trading,
            Contact = party.Text("Contact/Name"),
            Phone = party.Text("Contact/Telephone"),
            Email = party.Text("Contact/ElectronicMail"),
            VatId = schemes[true].FirstOrDefault(),
            TaxNumber = schemes[false].FirstOrDefault(),
            RegisterId = legal.Text("CompanyID"),
            LegalText = legal.Text("CompanyLegalForm"),
        };
    }

    private static Party ReadAddress(XElement? address) => new()
    {
        Street = [.. new[] { address.Text("StreetName"), address.Text("AdditionalStreetName"), address.Text("AddressLine/Line") }.OfType<string>()],
        PostCode = address.Text("PostalZone"),
        City = address.Text("CityName"),
        Region = address.Text("CountrySubentity"),
        Country = address.Text("Country/IdentificationCode"),
    };

    private static Line ReadLine(XElement line, int depth)
    {
        var item = line.At("Item");
        var quantity = line.At("InvoicedQuantity") ?? line.At("CreditedQuantity");
        return new Line
        {
            Id = line.Text("ID"),
            Name = item.Text("Name"),
            Description = item.Text("Description"),
            Notes = line.Texts("Note"),
            ArticleNumber = item.Text("SellersItemIdentification/ID"),
            Quantity = line.Number(quantity?.Name.LocalName ?? "InvoicedQuantity") ?? 0,
            Unit = quantity.Attr("unitCode"),
            Price = line.Amount("Price/PriceAmount"),
            PriceQuantity = line.PriceQuantity("Price/BaseQuantity"),
            Net = line.Amount("LineExtensionAmount"),
            TaxCategory = item.Text("ClassifiedTaxCategory/ID"),
            TaxRate = item.Number("ClassifiedTaxCategory/Percent"),
            Period = ReadPeriod(line),
            Adjustments = [.. line.All("AllowanceCharge").Select(ReadAdjustment)],
            Details = [.. item.All("AdditionalItemProperty").Select(p => new Detail(p.Text("Name") ?? "", p.Text("Value") ?? ""))],
            Parts = depth == InvoiceFile.DeepestLine ? [] : [.. line.All("SubInvoiceLine").Select(l => ReadLine(l, depth + 1))],
        };
    }

    private static Adjustment ReadAdjustment(XElement a) => new(
        IsCharge: a.Flag("ChargeIndicator"),
        Amount: a.Amount("Amount"),
        Reason: a.Text("AllowanceChargeReason"),
        Percent: a.Number("MultiplierFactorNumeric"),
        TaxCategory: a.Text("TaxCategory/ID"),
        TaxRate: a.Number("TaxCategory/Percent"));

    private static TaxGroup ReadTax(XElement t) => new(
        Category: t.Text("TaxCategory/ID"),
        Rate: t.Number("TaxCategory/Percent"),
        Base: t.Amount("TaxableAmount"),
        Amount: t.Amount("TaxAmount"),
        ExemptionReason: t.Text("TaxCategory/TaxExemptionReason"));

    private static Period? ReadPeriod(XElement e) => XmlNavigation.Period(e.Date("InvoicePeriod/StartDate"), e.Date("InvoicePeriod/EndDate"));

    private static Attachment ReadAttachment(XElement d)
    {
        var file = d.At("Attachment/EmbeddedDocumentBinaryObject");
        return Attachments.Create(d.Text("ID"), d.Text("DocumentDescription"), file, d.Text("Attachment/ExternalReference/URI"));
    }

    /// <summary>UBL has no field for the kind of a note, so XRechnung puts it in front: "#ADU#Text".</summary>
    private static string WithoutSubjectCode(string note) =>
        note.StartsWith('#') && note.IndexOf('#', 1) is 4 ? note[5..].TrimStart() : note;
}

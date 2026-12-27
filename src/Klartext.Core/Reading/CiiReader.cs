using System.Xml.Linq;

namespace Klartext.Reading;

/// <summary>Reads UN/CEFACT Cross Industry Invoices, which is also what ZUGFeRD and Factur-X carry.</summary>
internal static class CiiReader
{
    public static Invoice Read(XElement root)
    {
        var document = root.At("ExchangedDocument");
        var transaction = root.At("SupplyChainTradeTransaction");
        var agreement = transaction.At("ApplicableHeaderTradeAgreement");
        var delivery = transaction.At("ApplicableHeaderTradeDelivery");
        var settlement = transaction.At("ApplicableHeaderTradeSettlement");
        var means = settlement.At("SpecifiedTradeSettlementPaymentMeans");
        var totals = settlement.At("SpecifiedTradeSettlementHeaderMonetarySummation");
        var currency = settlement.Text("InvoiceCurrencyCode") ?? "EUR";
        var terms = PaymentTerms.Read(settlement.Texts("SpecifiedTradePaymentTerms/Description"));

        // a second amount repeats the tax in the currency of the tax office
        var taxes = totals.All("TaxTotalAmount").ToList();
        var tax = taxes.FirstOrDefault(t => t.Attr("currencyID") == currency) ?? taxes.FirstOrDefault();

        return new Invoice
        {
            Syntax = Syntax.Cii,
            Guideline = root.Text("ExchangedDocumentContext/GuidelineSpecifiedDocumentContextParameter/ID"),
            Number = document.Text("ID") ?? "",
            TypeCode = document.Text("TypeCode") ?? "380",
            Issued = document.Date("IssueDateTime/DateTimeString"),
            Due = settlement.Date("SpecifiedTradePaymentTerms/DueDateDateTime/DateTimeString"),
            Delivered = delivery.Date("ActualDeliverySupplyChainEvent/OccurrenceDateTime/DateTimeString"),
            Period = ReadPeriod(settlement),
            Currency = currency,
            BuyerReference = agreement.Text("BuyerReference"),
            References = [.. ReadReferences(agreement, delivery, settlement)],
            Notes = document.Texts("IncludedNote/Content"),
            Seller = ReadParty(agreement.At("SellerTradeParty")),
            Buyer = ReadParty(agreement.At("BuyerTradeParty")),
            Payee = settlement.Text("PayeeTradeParty/Name"),
            DeliveredTo = delivery.At("ShipToTradeParty") is { } shipTo && shipTo.At("PostalTradeAddress") is not null ? ReadParty(shipTo) : null,
            Payment = new Payment
            {
                MeansCode = means.Text("TypeCode"),
                Iban = means.Text("PayeePartyCreditorFinancialAccount/IBANID") ?? means.Text("PayeePartyCreditorFinancialAccount/ProprietaryID"),
                Bic = means.Text("PayeeSpecifiedCreditorFinancialInstitution/BICID"),
                AccountName = means.Text("PayeePartyCreditorFinancialAccount/AccountName"),
                Remittance = settlement.Text("PaymentReference"),
                Mandate = settlement.Text("SpecifiedTradePaymentTerms/DirectDebitMandateID"),
                DebitedIban = means.Text("PayerPartyDebtorFinancialAccount/IBANID"),
                Terms = terms.Text,
                CashDiscounts = terms.Discounts,
            },
            Lines = ReadLines(transaction),
            Adjustments = [
                .. settlement.All("SpecifiedTradeAllowanceCharge").Select(ReadAdjustment),
                .. settlement.All("SpecifiedLogisticsServiceCharge").Select(ReadFreight),
            ],
            Taxes = [.. settlement.All("ApplicableTradeTax").Select(ReadTax)],
            Totals = new Totals
            {
                Lines = totals.Amount("LineTotalAmount"),
                Allowances = totals.Amount("AllowanceTotalAmount"),
                Charges = totals.Amount("ChargeTotalAmount"),
                Net = totals.Amount("TaxBasisTotalAmount"),
                Tax = tax.Number() ?? 0,
                Gross = totals.Amount("GrandTotalAmount"),
                Prepaid = totals.Amount("TotalPrepaidAmount"),
                Rounding = totals.Amount("RoundingAmount"),
                Payable = totals.Amount("DuePayableAmount"),
            },
            Attachments = [
                .. agreement.All("AdditionalReferencedDocument")
                    .Where(d => d.At("AttachmentBinaryObject") is not null || d.At("URIID") is not null)
                    .Select(d => Attachments.Create(d.Text("IssuerAssignedID"), d.Text("Name"), d.At("AttachmentBinaryObject"), d.Text("URIID"))),
            ],
        };
    }

    private static IEnumerable<Reference> ReadReferences(XElement? agreement, XElement? delivery, XElement? settlement)
    {
        if (agreement.Text("BuyerOrderReferencedDocument/IssuerAssignedID") is { } order) yield return new(ReferenceKind.Order, order);
        if (agreement.Text("SellerOrderReferencedDocument/IssuerAssignedID") is { } sales) yield return new(ReferenceKind.SalesOrder, sales);
        if (agreement.Text("ContractReferencedDocument/IssuerAssignedID") is { } contract) yield return new(ReferenceKind.Contract, contract);
        if (agreement.Text("SpecifiedProcuringProject/ID") is { } project) yield return new(ReferenceKind.Project, project);
        if (delivery.Text("DespatchAdviceReferencedDocument/IssuerAssignedID") is { } note) yield return new(ReferenceKind.DeliveryNote, note);
        foreach (var earlier in settlement.All("InvoiceReferencedDocument"))
        {
            if (earlier.Text("IssuerAssignedID") is { } id) yield return new(ReferenceKind.Invoice, id, earlier.Date("FormattedIssueDateTime/DateTimeString"));
        }
    }

    private static Party ReadParty(XElement? party)
    {
        var name = party.Text("Name");
        var trading = party.Text("SpecifiedLegalOrganization/TradingBusinessName");
        var contact = party.At("DefinedTradeContact");
        var address = party.At("PostalTradeAddress");
        return new Party
        {
            Name = name ?? trading,
            TradingName = name is null || trading == name ? null : trading,
            Street = [.. new[] { address.Text("LineOne"), address.Text("LineTwo"), address.Text("LineThree") }.OfType<string>()],
            PostCode = address.Text("PostcodeCode"),
            City = address.Text("CityName"),
            Region = address.Text("CountrySubDivisionName"),
            Country = address.Text("CountryID"),
            Contact = contact.Text("PersonName") ?? contact.Text("DepartmentName"),
            Phone = contact.Text("TelephoneUniversalCommunication/CompleteNumber"),
            Email = contact.Text("EmailURIUniversalCommunication/URIID"),
            VatId = TaxRegistration("VA"),
            TaxNumber = TaxRegistration("FC"),
            RegisterId = party.Text("SpecifiedLegalOrganization/ID"),
            LegalText = party.Text("Description"),
        };

        string? TaxRegistration(string scheme) =>
            party.All("SpecifiedTaxRegistration/ID").FirstOrDefault(id => id.Attr("schemeID") == scheme).Value();
    }

    /// <summary>CII keeps sub-lines in the same flat list and lets them point at their parent.</summary>
    private static List<Line> ReadLines(XElement? transaction)
    {
        var elements = transaction.All("IncludedSupplyChainTradeLineItem").ToList();
        var children = elements.ToLookup(e => e.Text("AssociatedDocumentLineDocument/ParentLineID"));
        var ids = elements.Select(e => e.Text("AssociatedDocumentLineDocument/LineID")).ToHashSet();
        // every line belongs to one parent only, also when several lines have the same ID
        var placed = new HashSet<XElement>();
        return [.. elements.Where(e => e.Text("AssociatedDocumentLineDocument/ParentLineID") is not { } parent || !ids.Contains(parent)).Select(e => ReadLine(e, children, placed, 0))];
    }

    private static Line ReadLine(XElement line, ILookup<string?, XElement> children, HashSet<XElement> placed, int depth)
    {
        placed.Add(line);
        var product = line.At("SpecifiedTradeProduct");
        var price = line.At("SpecifiedLineTradeAgreement/NetPriceProductTradePrice");
        var quantity = line.At("SpecifiedLineTradeDelivery/BilledQuantity");
        var settlement = line.At("SpecifiedLineTradeSettlement");
        var id = line.Text("AssociatedDocumentLineDocument/LineID");
        return new Line
        {
            Id = id,
            Name = product.Text("Name"),
            Description = product.Text("Description"),
            Notes = line.Texts("AssociatedDocumentLineDocument/IncludedNote/Content"),
            ArticleNumber = product.Text("SellerAssignedID"),
            Quantity = line.Amount("SpecifiedLineTradeDelivery/BilledQuantity"),
            Unit = quantity.Attr("unitCode"),
            Price = price.Amount("ChargeAmount"),
            PriceQuantity = price.PriceQuantity("BasisQuantity"),
            Net = settlement.Amount("SpecifiedTradeSettlementLineMonetarySummation/LineTotalAmount"),
            TaxCategory = settlement.Text("ApplicableTradeTax/CategoryCode"),
            TaxRate = settlement.Number("ApplicableTradeTax/RateApplicablePercent"),
            Period = ReadPeriod(settlement),
            Adjustments = [.. settlement.All("SpecifiedTradeAllowanceCharge").Select(ReadAdjustment)],
            Details = [.. product.All("ApplicableProductCharacteristic").Select(c => new Detail(c.Text("Description") ?? "", c.Text("Value") ?? ""))],
            Parts = id is null || depth == InvoiceFile.DeepestLine ? [] : [.. children[id].Where(placed.Add).Select(c => ReadLine(c, children, placed, depth + 1))],
        };
    }

    private static Adjustment ReadAdjustment(XElement a) => new(
        IsCharge: a.Flag("ChargeIndicator/Indicator"),
        Amount: a.Amount("ActualAmount"),
        Reason: a.Text("Reason"),
        Percent: a.Number("CalculationPercent"),
        TaxCategory: a.Text("CategoryTradeTax/CategoryCode"),
        TaxRate: a.Number("CategoryTradeTax/RateApplicablePercent"));

    private static Adjustment ReadFreight(XElement a) => new(
        IsCharge: true,
        Amount: a.Amount("AppliedAmount"),
        Reason: a.Text("Description"),
        Percent: null,
        TaxCategory: a.Text("AppliedTradeTax/CategoryCode"),
        TaxRate: a.Number("AppliedTradeTax/RateApplicablePercent"));

    private static TaxGroup ReadTax(XElement t) => new(
        Category: t.Text("CategoryCode"),
        Rate: t.Number("RateApplicablePercent"),
        Base: t.Amount("BasisAmount"),
        Amount: t.Amount("CalculatedAmount"),
        ExemptionReason: t.Text("ExemptionReason"));

    private static Period? ReadPeriod(XElement? e) => XmlNavigation.Period(
        e.Date("BillingSpecifiedPeriod/StartDateTime/DateTimeString"),
        e.Date("BillingSpecifiedPeriod/EndDateTime/DateTimeString"));
}

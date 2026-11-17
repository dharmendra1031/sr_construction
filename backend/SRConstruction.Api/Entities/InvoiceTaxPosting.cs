namespace SRConstruction.Api.Entities;

public sealed class InvoiceTaxPosting
{
    public int Id { get; set; }
    public string DocumentType { get; set; } = "";
    public int DocumentId { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public string SellerGstin { get; set; } = "";
    public string BuyerGstin { get; set; } = "";
    public string SellerStateCode { get; set; } = "";
    public string PlaceOfSupplyStateCode { get; set; } = "";
    public string TaxMode { get; set; } = "";
    public string TdsSection { get; set; } = "";
    public decimal TdsRate { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }
    public decimal GstTotal { get; set; }
    public decimal InvoiceTotal { get; set; }
    public decimal EstimatedTds { get; set; }
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }
    public List<InvoiceTaxLine> Lines { get; set; } = [];
}

public sealed class InvoiceTaxLine
{
    public int Id { get; set; }
    public int InvoiceTaxPostingId { get; set; }
    public int SourceLineId { get; set; }
    public string HsnSac { get; set; } = "";
    public decimal TaxableAmount { get; set; }
    public decimal GstRate { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }

    public InvoiceTaxPosting Posting { get; set; } = null!;
}

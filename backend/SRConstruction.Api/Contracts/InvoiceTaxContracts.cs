using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class InvoiceTaxPostingRequest
{
    [Required, RegularExpression("Purchase|RaBill")]
    public string DocumentType { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int DocumentId { get; set; }

    [Required, RegularExpression("IntraState|InterState|Exempt")]
    public string TaxMode { get; set; } = "";

    [MaxLength(15)]
    public string SellerGstin { get; set; } = "";

    [MaxLength(15)]
    public string BuyerGstin { get; set; } = "";

    [Required, RegularExpression(@"^\d{2}$")]
    public string SellerStateCode { get; set; } = "";

    [Required, RegularExpression(@"^\d{2}$")]
    public string PlaceOfSupplyStateCode { get; set; } = "";

    [MaxLength(60)]
    public string TdsSection { get; set; } = "";

    [Range(typeof(decimal), "0", "30")]
    public decimal TdsRate { get; set; }

    public bool ComplianceConfirmed { get; set; }

    [Required, MinLength(1), MaxLength(50)]
    public List<InvoiceTaxLineRequest> Lines { get; set; } = [];
}

public sealed class InvoiceTaxLineRequest
{
    [Range(1, int.MaxValue)]
    public int SourceLineId { get; set; }

    [Required, RegularExpression(@"^\d{4,8}$")]
    public string HsnSac { get; set; } = "";

    [Range(typeof(decimal), "0", "40")]
    public decimal GstRate { get; set; }
}

public sealed record InvoiceTaxLineResponse(
    int SourceLineId, string HsnSac, decimal TaxableAmount,
    decimal GstRate, decimal Cgst, decimal Sgst, decimal Igst,
    decimal GstTotal, decimal Total);

public sealed record InvoiceTaxPostingResponse(
    int? Id, string DocumentType, int DocumentId, DateOnly InvoiceDate,
    string InvoiceNumber, string SellerGstin, string BuyerGstin,
    string SellerStateCode, string PlaceOfSupplyStateCode, string TaxMode,
    decimal TaxableAmount, decimal Cgst, decimal Sgst, decimal Igst,
    decimal GstTotal, decimal InvoiceTotal, string TdsSection,
    decimal TdsRate, decimal EstimatedTds, DateTime? PostedUtc,
    IReadOnlyList<InvoiceTaxLineResponse> Lines);

public sealed record TaxRegisterRowResponse(
    int Id, string DocumentType, int DocumentId, DateOnly InvoiceDate,
    string InvoiceNumber, string TaxMode, decimal TaxableAmount,
    decimal Cgst, decimal Sgst, decimal Igst, decimal GstTotal,
    decimal InvoiceTotal, string TdsSection, decimal EstimatedTds);
public sealed record TaxRegisterTotalsResponse(
    int Documents, decimal TaxableAmount, decimal Cgst, decimal Sgst,
    decimal Igst, decimal GstTotal, decimal InvoiceTotal, decimal EstimatedTds,
    decimal PurchaseGst, decimal OutputGst);

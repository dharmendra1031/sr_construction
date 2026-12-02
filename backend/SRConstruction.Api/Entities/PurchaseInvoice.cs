namespace SRConstruction.Api.Entities;

public sealed class PurchaseInvoice
{
    public int Id { get; set; }
    public int SupplierId { get; set; }
    public int? SiteId { get; set; }
    public int? WarehouseId { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public DateOnly InvoiceDate { get; set; }
    public string Notes { get; set; } = "";
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public int CreatedByUserId { get; set; }
    public DateTime? CancelledUtc { get; set; }
    public int? CancelledByUserId { get; set; }
    public string? CancellationReason { get; set; }

    public PurchaseReceipt? Receipt { get; set; }
    public SupplierTdsWithholding? Withholding { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public Site? Site { get; set; }
    public Warehouse? Warehouse { get; set; }
    public List<PurchaseInvoiceLine> Lines { get; set; } = [];
    public List<PurchasePayment> Payments { get; set; } = [];
}

public sealed class PurchaseInvoiceLine
{
    public int Id { get; set; }
    public int PurchaseInvoiceId { get; set; }
    public int MaterialId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string Unit { get; set; } = "";

    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
    public Material Material { get; set; } = null!;
    public List<PurchaseReturn> Returns { get; set; } = [];
}

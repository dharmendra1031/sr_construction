namespace SRConstruction.Api.Entities;

public sealed class InvoiceTaxAdjustment
{
    public int Id { get; set; }
    public int InvoiceTaxPostingId { get; set; }
    public string SourceType { get; set; } = "";
    public int SourceId { get; set; }
    public string SourceNumber { get; set; } = "";
    public DateOnly AdjustmentDate { get; set; }
    public string Reason { get; set; } = "";
    public decimal TaxableAmount { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }
    public int PostedByUserId { get; set; }
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;

    public InvoiceTaxPosting Posting { get; set; } = null!;
    public List<InvoiceTaxAdjustmentLine> Lines { get; set; } = [];
}

public sealed class InvoiceTaxAdjustmentLine
{
    public int Id { get; set; }
    public int InvoiceTaxAdjustmentId { get; set; }
    public int SourceLineId { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }

    public InvoiceTaxAdjustment Adjustment { get; set; } = null!;
}

namespace SRConstruction.Api.Entities;

public sealed class OpeningStockEntry
{
    public int Id { get; set; }
    public int SiteId { get; set; }
    public int MaterialId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public Site Site { get; set; } = null!;
    public Material Material { get; set; } = null!;
}

namespace SRConstruction.Api.Entities;

// A voucher groups material lines; older standalone transfers retain their identity.
public sealed class MaterialTransferVoucher
{
    public int Id { get; set; }
    public Guid RequestId { get; set; }
}

public sealed class MaterialTransfer
{
    public int Id { get; set; }
    public Guid RequestId { get; set; }
    public int? VoucherId { get; set; }
    public MaterialTransferVoucher? Voucher { get; set; }
    public int? FromSiteId { get; set; }
    public int? FromWarehouseId { get; set; }
    public int? ToSiteId { get; set; }
    public int? ToWarehouseId { get; set; }
    public int MaterialId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Value { get; set; }
    public decimal RemainingQuantity { get; set; }
    public decimal RemainingValue { get; set; }
    public string Unit { get; set; } = "";
    public string Remarks { get; set; } = "";
    public DateTime DispatchedUtc { get; set; }
    public int DispatchedByUserId { get; set; }

    public Site? FromSite { get; set; }
    public Warehouse? FromWarehouse { get; set; }
    public Site? ToSite { get; set; }
    public Warehouse? ToWarehouse { get; set; }
    public Material Material { get; set; } = null!;
    public List<MaterialTransferEvent> Events { get; set; } = [];
}

public sealed class MaterialTransferEvent
{
    public int Id { get; set; }
    public int TransferId { get; set; }
    public Guid RequestId { get; set; }
    public string Kind { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Value { get; set; }
    public string Remarks { get; set; } = "";
    public DateTime PostedUtc { get; set; }
    public int PostedByUserId { get; set; }
    public MaterialTransfer Transfer { get; set; } = null!;
}

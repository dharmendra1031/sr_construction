using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class MaterialTransferRequest
{
    public Guid RequestId { get; set; }
    [Range(1, int.MaxValue)] public int? FromSiteId { get; set; }
    [Range(1, int.MaxValue)] public int? FromWarehouseId { get; set; }
    [Range(1, int.MaxValue)] public int? ToSiteId { get; set; }
    [Range(1, int.MaxValue)] public int? ToWarehouseId { get; set; }
    [Range(1, int.MaxValue)] public int MaterialId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
    [MaxLength(200)] public string? Remarks { get; set; }
}

public sealed class MaterialTransferVoucherRequest
{
    public Guid RequestId { get; set; }
    [Range(1, int.MaxValue)] public int? FromSiteId { get; set; }
    [Range(1, int.MaxValue)] public int? FromWarehouseId { get; set; }
    [Range(1, int.MaxValue)] public int? ToSiteId { get; set; }
    [Range(1, int.MaxValue)] public int? ToWarehouseId { get; set; }
    [MaxLength(200)] public string? Remarks { get; set; }
    [Required, MinLength(1), MaxLength(100)]
    public List<MaterialTransferLineRequest> Lines { get; set; } = [];
}

public sealed class MaterialTransferLineRequest
{
    [Range(1, int.MaxValue)] public int MaterialId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
}

public sealed record MaterialTransferVoucherResponse(int Id, IReadOnlyList<MaterialTransferResponse> Lines);

public sealed class MaterialTransferReceiptRequest
{
    public Guid RequestId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
    [MaxLength(200)] public string? Remarks { get; set; }
}

public sealed class MaterialTransferVoucherReceiptRequest
{
    [Required, MinLength(1), MaxLength(100)]
    public List<MaterialTransferVoucherReceiptLine> Lines { get; set; } = [];
}

public sealed class MaterialTransferVoucherReceiptLine
{
    [Range(1, int.MaxValue)] public int TransferId { get; set; }
    public Guid RequestId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
    [MaxLength(200)] public string? Remarks { get; set; }
}

public sealed class MaterialTransferLossRequest
{
    public Guid RequestId { get; set; }
    [Range(typeof(decimal), "0.001", "1000000")] public decimal Quantity { get; set; }
    [Required, MaxLength(20)] public string Kind { get; set; } = "";
    [Required, MaxLength(200)] public string Remarks { get; set; } = "";
}

public sealed record MaterialTransferEventResponse(int Id, string Kind, decimal Quantity,
    decimal Value, string Remarks, DateTime PostedUtc, int PostedByUserId);

public sealed record MaterialTransferResponse(int Id, int? FromSiteId, int? FromWarehouseId,
    int? ToSiteId, int? ToWarehouseId, string FromLocation, string ToLocation,
    int MaterialId, string MaterialName, string Unit, decimal Quantity, decimal Value,
    decimal ReceivedQuantity, decimal LostQuantity, decimal RemainingQuantity,
    decimal RemainingValue, string Status, string Remarks, DateTime DispatchedUtc,
    int DispatchedByUserId, IReadOnlyList<MaterialTransferEventResponse> Events, int? VoucherId = null);

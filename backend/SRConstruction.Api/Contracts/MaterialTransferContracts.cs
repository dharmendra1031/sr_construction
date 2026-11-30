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

 // A register row represents one complete voucher, or one pre-voucher legacy transfer.
public sealed record MaterialTransferRegisterResponse(int Id, int? VoucherId, IReadOnlyList<MaterialTransferResponse> Lines)
{
    public int LineCount => Lines.Count;
    public int PendingLineCount => Lines.Count(x => x.RemainingQuantity > 0);
    public decimal Value => Lines.Sum(x => x.Value);
    public decimal RemainingValue => Lines.Sum(x => x.RemainingValue);
    public decimal ReceivedValue => Lines.SelectMany(x => x.Events).Where(x => x.Kind == "Received").Sum(x => x.Value);
    public decimal LossValue => Lines.SelectMany(x => x.Events).Where(x => x.Kind != "Received").Sum(x => x.Value);
    public string Status => PendingLineCount == 0
        ? (Lines.Any(x => x.LostQuantity > 0) ? "Resolved" : "Received")
        : (Lines.Any(x => x.ReceivedQuantity > 0 || x.LostQuantity > 0) ? "PartiallyReceived" : "InTransit");
}

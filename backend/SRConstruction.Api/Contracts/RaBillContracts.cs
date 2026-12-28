using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class RaBillDraftRequest
{
    [Range(1, int.MaxValue)]
    public int ProjectId { get; set; }

    [Required, MaxLength(50)]
    public string BillNumber { get; set; } = "";

    public DateOnly BillDate { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }

    [MaxLength(500)]
    public string Notes { get; set; } = "";

    [Required, MinLength(1), MaxLength(50)]
    public List<RaBillLineRequest> Lines { get; set; } = [];

    public bool IssueNow { get; set; }
    public bool MeasurementVerified { get; set; }
    [Range(1, int.MaxValue)]
    public int? ExpectedCustomerId { get; set; }
}

public sealed class RaBillLineRequest
{
    [MaxLength(200)]
    public string? Description { get; set; }

    [Required, MaxLength(30)]
    public string Unit { get; set; } = "";

    [Range(typeof(decimal), "0.001", "1000000")]
    public decimal Quantity { get; set; }

    [Range(typeof(decimal), "0", "1000000")]
    public decimal Rate { get; set; }
}

public sealed record RaBillLineResponse(
    int Id, string Description, string Unit, decimal Quantity,
    decimal Rate, decimal Amount);

public sealed record RaBillResponse(
    int Id, int ProjectId, string ProjectName, string ClientName,
    string BillNumber, DateOnly BillDate, DateOnly PeriodStart,
    DateOnly PeriodEnd, string Notes, string Status, decimal Amount,
    DateTime CreatedUtc, IReadOnlyList<RaBillLineResponse> Lines,
    int? CustomerId, string? IssuedCustomerName, DateTime? IssuedUtc,
    decimal CreditedAmount, decimal? OpenAmount, int ProjectCustomerId);

public sealed class RaBillIssueRequest
{
    [Range(1, int.MaxValue)]
    public int? CustomerId { get; set; }

    public bool MeasurementVerified { get; set; }
}

public sealed record RaBillIssueResponse(
    int Id, int RaBillId, int CustomerId, string CustomerName,
    decimal Amount, DateTime IssuedUtc);

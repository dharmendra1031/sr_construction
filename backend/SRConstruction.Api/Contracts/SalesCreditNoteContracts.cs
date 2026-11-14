using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class SalesCreditNoteRequest
{
    [Range(1, int.MaxValue)]
    public int RaBillId { get; set; }

    [Required, MaxLength(50)]
    public string CreditNumber { get; set; } = "";

    public DateOnly CreditDate { get; set; }

    [Range(typeof(decimal), "0.01", "1000000000000")]
    public decimal Amount { get; set; }

    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";
}

public sealed record SalesCreditNoteResponse(
    int Id, int RaBillId, string RaBillNumber,
    int CustomerId, string CustomerName,
    int ProjectId, string ProjectName,
    string CreditNumber, DateOnly CreditDate,
    decimal Amount, string Reason, DateTime PostedUtc);

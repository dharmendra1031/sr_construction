namespace SRConstruction.Api.Entities;

public sealed class CustomerReceipt
{
    public int Id { get; set; }
    public int RaBillIssueId { get; set; }
    public int? VoucherId { get; set; }
    public int MoneyAccountId { get; set; }
    public string Reference { get; set; } = "";
    public DateOnly ReceiptDate { get; set; }
    public decimal Amount { get; set; }
    public string Notes { get; set; } = "";
    public DateTime PostedUtc { get; set; } = DateTime.UtcNow;
    public int PostedByUserId { get; set; }

    public RaBillIssue Issue { get; set; } = null!;
    public MoneyAccount Account { get; set; } = null!;
    public CustomerReceiptReversal? Reversal { get; set; }
}

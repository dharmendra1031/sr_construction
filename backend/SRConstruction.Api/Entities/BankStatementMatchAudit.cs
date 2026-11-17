namespace SRConstruction.Api.Entities;

public sealed class BankStatementMatchAudit
{
    public int Id { get; set; }
    public int BankStatementEntryId { get; set; }
    public string Action { get; set; } = "";
    public string SourceKind { get; set; } = "";
    public int SourceId { get; set; }
    public string Reason { get; set; } = "";
    public int PerformedByUserId { get; set; }
    public DateTime PerformedUtc { get; set; } = DateTime.UtcNow;

    public BankStatementEntry Entry { get; set; } = null!;
}

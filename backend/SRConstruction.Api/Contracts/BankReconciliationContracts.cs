using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class BankStatementEntryRequest
{
    [Range(1, int.MaxValue)]
    public int BankAccountId { get; set; }

    public DateOnly TransactionDate { get; set; }

    [Required, MaxLength(100)]
    public string Reference { get; set; } = "";

    [MaxLength(300)]
    public string Description { get; set; } = "";

    [Required, RegularExpression("In|Out")]
    public string Direction { get; set; } = "";

    [Range(typeof(decimal), "0.01", "1000000000000")]
    public decimal Amount { get; set; }
}

public sealed class BankStatementMatchRequest
{
    [Required, MaxLength(40)]
    public string SourceKind { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int SourceId { get; set; }
}

public sealed class BankStatementClosingRequest
{
    [Range(1, int.MaxValue)]
    public int BankAccountId { get; set; }

    public DateOnly ClosingDate { get; set; }

    [Range(typeof(decimal), "0", "1000000000000")]
    public decimal ClosingBalance { get; set; }
}

public sealed record BankStatementEntryResponse(
    int Id, int BankAccountId, DateOnly TransactionDate, string Reference,
    string Description, string Direction, decimal Amount, bool IsMatched,
    string? MatchedSourceKind, int? MatchedSourceId, DateTime? MatchedUtc);

public sealed record BankBookCandidateResponse(
    string SourceKind, int SourceId, DateOnly Date, string Reference,
    string Direction, decimal Amount);

public sealed record BankStatementClosingResponse(
    int Id, int BankAccountId, DateOnly ClosingDate,
    decimal ClosingBalance, DateTime RecordedUtc);

public sealed record BankReconciliationSummaryResponse(
    int BankAccountId, DateOnly? ClosingDate, decimal? StatementBalance,
    decimal BookBalance, decimal? Difference, int MatchedEntries,
    int UnmatchedStatementEntries, int UnmatchedBookEntries, bool IsReconciled);

public sealed class BankStatementImportRequest
{
    [Range(1, int.MaxValue)]
    public int BankAccountId { get; set; }

    [Required, MinLength(1), MaxLength(200)]
    public List<BankStatementImportLineRequest> Entries { get; set; } = [];
}

public sealed class BankStatementImportLineRequest
{
    public DateOnly TransactionDate { get; set; }

    [Required, MaxLength(100)]
    public string Reference { get; set; } = "";

    [MaxLength(300)]
    public string Description { get; set; } = "";

    [Required, RegularExpression("In|Out")]
    public string Direction { get; set; } = "";

    [Range(typeof(decimal), "0.01", "1000000000000")]
    public decimal Amount { get; set; }
}

public sealed record BankStatementImportResponse(int BankAccountId, int ImportedCount);

public sealed class BankStatementUnmatchRequest
{
    [Required, MinLength(5), MaxLength(200)]
    public string Reason { get; set; } = "";
}

public sealed record BankStatementMatchAuditResponse(
    int Id, int BankStatementEntryId, string Action,
    string SourceKind, int SourceId, string Reason,
    int PerformedByUserId, DateTime PerformedUtc);

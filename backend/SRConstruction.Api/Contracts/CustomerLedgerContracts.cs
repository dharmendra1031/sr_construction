namespace SRConstruction.Api.Contracts;

public sealed record CustomerLedgerEntryResponse(
    int Id, string Type, int CustomerId, string CustomerName,
    int RaBillId, string RaBillNumber, int ProjectId, string ProjectName,
    string Number, DateOnly Date, DateTime PostedUtc,
    string Description, decimal Debit, decimal Credit, decimal Balance);

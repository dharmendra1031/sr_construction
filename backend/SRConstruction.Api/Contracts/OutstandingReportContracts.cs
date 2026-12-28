namespace SRConstruction.Api.Contracts;

public sealed record OutstandingReportResponse(
    int PartyId, string PartyCode, string PartyName, string Type,
    int OpenDocuments, DateOnly? LastActivity, decimal Billed,
    decimal Adjustments, decimal Paid, decimal Outstanding,
    decimal WithheldTds = 0m, decimal DirectCashIn = 0m, decimal DirectCashOut = 0m);

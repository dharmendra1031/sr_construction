namespace SRConstruction.Api.Contracts;

public sealed record DashboardDay(DateOnly Date, decimal MoneyIn, decimal MoneyOut);
public sealed record DashboardProject(int ProjectId, string Name, decimal NetReceipts,
    decimal NetSupplierPayments, decimal KnownMaterialIssueCost, int UnvaluedIssueLines);
public sealed record DashboardRecent(string Kind, DateOnly Date, string Reference,
    decimal MoneyIn, decimal MoneyOut);
public sealed record DashboardActivityResponse(DateOnly From, DateOnly To,
    decimal MoneyIn, decimal MoneyOut, IReadOnlyList<DashboardDay> Days,
    IReadOnlyList<DashboardProject> Projects, IReadOnlyList<DashboardRecent> Recent);

using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.SupplierEditors)]
[Route("api/dashboard")]
public sealed class DashboardController(ConstructionDbContext db, TimeProvider clock) : ControllerBase
{
    // Company cash flow uses the same funded sources and transaction dates as
    // Day Book, but excludes internal transfers (not company income or expense).
    [HttpGet("activity")]
    public async Task<ActionResult<DashboardActivityResponse>> Activity(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        var first = new DateOnly(today.Year, today.Month, 1);
        var startUtc = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), TimeSpan.FromMinutes(330)).UtcDateTime;
        var endUtc = new DateTimeOffset(today.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromMinutes(330)).UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var days = new Dictionary<DateOnly, (decimal In, decimal Out)>();
        var projects = new Dictionary<int, (decimal Receipts, decimal Payments, decimal Cost, int Unknown)>();
        var recent = new List<(DateTime Posted, DashboardRecent Row)>();
        async Task Read(IQueryable<Flow> source, string kind, bool incoming, int projectEffect)
        {
            // Aggregate in SQL; only grouped daily/project results and six recent
            // vouchers are materialized for each source, not all historical rows.
            var query = source.Where(x => x.Date >= first && x.Date <= today);
            var groups = await query.GroupBy(x => new { x.Date, x.ProjectId })
                .Select(g => new { g.Key.Date, g.Key.ProjectId, Amount = g.Sum(x => x.Amount) }).ToListAsync(ct);
            foreach (var group in groups)
            {
                var day = days.GetValueOrDefault(group.Date);
                days[group.Date] = incoming ? (day.In + group.Amount, day.Out) : (day.In, day.Out + group.Amount);
                if (group.ProjectId is int projectId && projectEffect != 0)
                {
                    var project = projects.GetValueOrDefault(projectId);
                    if (projectEffect == 1) project.Receipts += incoming ? group.Amount : -group.Amount;
                    else project.Payments += incoming ? -group.Amount : group.Amount;
                    projects[projectId] = project;
                }
            }
            var latest = await query.GroupBy(x => new { x.Voucher, x.Reference, x.Date })
                .Select(g => new { g.Key.Reference, g.Key.Date, Posted = g.Max(x => x.Posted), Amount = g.Sum(x => x.Amount) })
                .OrderByDescending(x => x.Posted).ThenByDescending(x => x.Reference).Take(6).ToListAsync(ct);
            recent.AddRange(latest.Select(x => (x.Posted, new DashboardRecent(kind, x.Date, x.Reference,
                incoming ? x.Amount : 0m, incoming ? 0m : x.Amount))));
        }

        await Read(db.CustomerReceipts.AsNoTracking().Select(x => new Flow
        {
            Voucher = x.VoucherId ?? x.Id, Reference = x.Reference, Date = x.ReceiptDate,
            Posted = x.PostedUtc, Amount = x.Amount, ProjectId = x.Issue.RaBill.ProjectId
        }), "Customer receipt", true, 1);
        await Read(db.CustomerReceiptReversals.AsNoTracking().Select(x => new Flow
        {
            Voucher = x.Receipt.VoucherId ?? x.Receipt.Id, Reference = x.Receipt.Reference, Date = x.ReversalDate,
            Posted = x.PostedUtc, Amount = x.Receipt.Amount, ProjectId = x.Receipt.Issue.RaBill.ProjectId
        }), "Receipt reversal", false, 1);
        await Read(db.SupplierPaymentAllocations.AsNoTracking().Select(x => new Flow
        {
            Voucher = x.Payment.VoucherId ?? x.Payment.Id, Reference = x.Payment.Reference, Date = x.Payment.PaymentDate,
            Posted = x.AllocatedUtc, Amount = x.Payment.Amount,
            ProjectId = x.Payment.Invoice.Site == null ? null : (int?)x.Payment.Invoice.Site.ProjectId
        }), "Supplier payment", false, 2);
        await Read(db.SupplierPaymentReversals.AsNoTracking().Where(x => x.Payment.Allocation != null).Select(x => new Flow
        {
            Voucher = x.Payment.VoucherId ?? x.Payment.Id, Reference = x.Payment.Reference, Date = x.ReversalDate,
            Posted = x.PostedUtc, Amount = x.Payment.Amount,
            ProjectId = x.Payment.Invoice.Site == null ? null : (int?)x.Payment.Invoice.Site.ProjectId
        }), "Supplier payment reversal", true, 2);
        foreach (var direction in new[] { "In", "Out" })
            await Read(db.CustomerCashEntries.AsNoTracking().Where(x => x.Direction == direction).Select(x => new Flow
            {
                Voucher = x.Id, Reference = x.Reference == "" ? "CC-" + x.Id : x.Reference, Date = x.EntryDate, Posted = x.PostedUtc,
                Amount = x.Amount, ProjectId = x.ProjectId
            }), "Customer cash " + direction.ToLowerInvariant(), direction == "In", 1);

        foreach (var direction in new[] { "In", "Out" })
            await Read(db.SupplierCashEntries.AsNoTracking().Where(x => x.Direction == direction).Select(x => new Flow
            {
                Voucher = x.Id, Reference = x.Reference == "" ? "SC-" + x.Id : x.Reference, Date = x.EntryDate, Posted = x.PostedUtc,
                Amount = x.Amount, ProjectId = null
            }), "Supplier cash " + direction.ToLowerInvariant(), direction == "In", 0);

        var material = await db.StockMovements.AsNoTracking()
            .Where(x => x.Kind == StockMovementKind.SiteIssue && x.SiteId != null && x.PostedUtc >= startUtc && x.PostedUtc < endUtc)
            .GroupBy(x => x.Site!.ProjectId).Select(g => new
            {
                ProjectId = g.Key, Cost = g.Sum(x => x.IssueCost ?? 0m),
                Unknown = g.Count(x => x.IssueCost == null)
            }).ToListAsync(ct);
        foreach (var issue in material)
        {
            var project = projects.GetValueOrDefault(issue.ProjectId);
            project.Cost = issue.Cost;
            project.Unknown = issue.Unknown;
            projects[issue.ProjectId] = project;
        }
        var topIds = projects.OrderByDescending(x => Math.Abs(x.Value.Receipts) + Math.Abs(x.Value.Payments) + Math.Abs(x.Value.Cost))
            .ThenBy(x => x.Key).Take(6).Select(x => x.Key).ToArray();
        var names = await db.Projects.AsNoTracking().Where(x => topIds.Contains(x.Id))
            .Select(x => new { x.Id, x.Name }).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var rows = topIds.Where(names.ContainsKey).Select(id => {
            var p = projects[id];
            return new DashboardProject(id, names[id], p.Receipts, p.Payments, p.Cost, p.Unknown);
        }).ToList();
        await transaction.CommitAsync(ct);
        var series = Enumerable.Range(0, today.DayNumber - first.DayNumber + 1).Select(i =>
        {
            var date = first.AddDays(i); var amounts = days.GetValueOrDefault(date);
            return new DashboardDay(date, amounts.In, amounts.Out);
        }).ToList();
        return Ok(new DashboardActivityResponse(first, today, series.Sum(x => x.MoneyIn), series.Sum(x => x.MoneyOut),
            series, rows, recent.OrderByDescending(x => x.Posted).ThenBy(x => x.Row.Reference).Take(6).Select(x => x.Row).ToList()));
    }

    private sealed class Flow
    {
        public int Voucher { get; init; }
        public string Reference { get; init; } = "";
        public DateOnly Date { get; init; }
        public DateTime Posted { get; init; }
        public decimal Amount { get; init; }
        public int? ProjectId { get; init; }
    }
}

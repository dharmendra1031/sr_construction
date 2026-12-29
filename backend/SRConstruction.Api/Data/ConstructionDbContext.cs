using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Data;

public sealed class ConstructionDbContext(DbContextOptions<ConstructionDbContext> options)
    : IdentityUserContext<AppUser, int>(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectFinancialEvent> ProjectFinancialEvents => Set<ProjectFinancialEvent>();
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<MaterialClassification> MaterialClassifications => Set<MaterialClassification>();
    public DbSet<MaterialUnit> MaterialUnits => Set<MaterialUnit>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<OpeningStockEntry> OpeningStockEntries => Set<OpeningStockEntry>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<MaterialTransferVoucher> MaterialTransferVouchers => Set<MaterialTransferVoucher>();
    public DbSet<MaterialTransfer> MaterialTransfers => Set<MaterialTransfer>();
    public DbSet<MaterialTransferEvent> MaterialTransferEvents => Set<MaterialTransferEvent>();
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines => Set<PurchaseInvoiceLine>();
    public DbSet<PurchaseReceipt> PurchaseReceipts => Set<PurchaseReceipt>();
    public DbSet<PurchasePayment> PurchasePayments => Set<PurchasePayment>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<RaBill> RaBills => Set<RaBill>();
    public DbSet<RaBillLine> RaBillLines => Set<RaBillLine>();
    public DbSet<RaBillIssue> RaBillIssues => Set<RaBillIssue>();
    public DbSet<SalesCreditNote> SalesCreditNotes => Set<SalesCreditNote>();
    public DbSet<MoneyAccount> MoneyAccounts => Set<MoneyAccount>();
    public DbSet<MoneyTransfer> MoneyTransfers => Set<MoneyTransfer>();
    public DbSet<CustomerReceipt> CustomerReceipts => Set<CustomerReceipt>();
    public DbSet<CustomerCashEntry> CustomerCashEntries => Set<CustomerCashEntry>();
    public DbSet<SupplierCashEntry> SupplierCashEntries => Set<SupplierCashEntry>();
    public DbSet<CustomerReceiptReversal> CustomerReceiptReversals => Set<CustomerReceiptReversal>();
    public DbSet<SupplierPaymentAllocation> SupplierPaymentAllocations => Set<SupplierPaymentAllocation>();
    public DbSet<SupplierPaymentReversal> SupplierPaymentReversals => Set<SupplierPaymentReversal>();
    public DbSet<BankStatementEntry> BankStatementEntries => Set<BankStatementEntry>();
    public DbSet<BankStatementClosing> BankStatementClosings => Set<BankStatementClosing>();
    public DbSet<BankStatementMatchAudit> BankStatementMatchAudits => Set<BankStatementMatchAudit>();
    public DbSet<InvoiceTaxPosting> InvoiceTaxPostings => Set<InvoiceTaxPosting>();
    public DbSet<InvoiceTaxLine> InvoiceTaxLines => Set<InvoiceTaxLine>();
    public DbSet<InvoiceTaxAdjustment> InvoiceTaxAdjustments => Set<InvoiceTaxAdjustment>();
    public DbSet<InvoiceTaxAdjustmentLine> InvoiceTaxAdjustmentLines => Set<InvoiceTaxAdjustmentLine>();
    public DbSet<SupplierTdsWithholding> SupplierTdsWithholdings => Set<SupplierTdsWithholding>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(30).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.Property(x => x.CreatedUtc).HasColumnType("datetime2");
            entity.ToTable("AspNetUsers", table => table.HasCheckConstraint(
                "CK_AspNetUsers_Role", "[Role] IN ('Admin','ProjectManager','StoreKeeper','Accountant','Viewer')"));
        });

        // Keep Identity's composite keys within SQL Server index limits.
        modelBuilder.Entity<Microsoft.AspNetCore.Identity.IdentityUserLogin<int>>(entity =>
        {
            entity.Property(x => x.LoginProvider).HasMaxLength(128);
            entity.Property(x => x.ProviderKey).HasMaxLength(128);
        });
        modelBuilder.Entity<Microsoft.AspNetCore.Identity.IdentityUserToken<int>>(entity =>
        {
            entity.Property(x => x.LoginProvider).HasMaxLength(128);
            entity.Property(x => x.Name).HasMaxLength(128);
        });

        modelBuilder.Entity<Project>(entity =>
        {
            entity.ToTable("Projects", table =>
            {
                table.HasCheckConstraint("CK_Projects_ContractValue", "[ContractValue] >= 0");
                table.HasCheckConstraint("CK_Projects_Progress", "[ProgressPercentage] >= 0 AND [ProgressPercentage] <= 100");
                table.HasCheckConstraint("CK_Projects_FinanciallyClosed", "[FinanciallyClosedUtc] IS NULL OR [IsActive] = 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.HasIndex(x => x.CustomerId);
            entity.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Location).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ManagerName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.ContractValue).HasPrecision(18, 2);
            entity.Property(x => x.ProgressPercentage).HasPrecision(5, 2);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<Site>(entity =>
        {
            entity.ToTable("Sites");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.ProjectId, x.Code }).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Location).HasMaxLength(200).IsRequired();
            entity.Property(x => x.SupervisorName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.WorkStage).HasMaxLength(120).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasOne(x => x.Project)
                .WithMany(x => x.Sites)
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Warehouse>(entity =>
        {
            entity.ToTable("Warehouses");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Location).HasMaxLength(200).IsRequired();
            entity.Property(x => x.SupervisorName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable("Customers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.ContactName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.Phone).IsUnique().HasFilter(PartyMobileNumbers.NonEmptyFilter);
            entity.Property(x => x.City).HasMaxLength(100).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("Suppliers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.ContactName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => x.Phone).IsUnique().HasFilter(PartyMobileNumbers.NonEmptyFilter);
            entity.Property(x => x.City).HasMaxLength(100).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<OpeningStockEntry>(entity =>
        {
            entity.ToTable("OpeningStockEntries", table =>
            {
                table.HasCheckConstraint("CK_OpeningStock_Voucher", "[VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL)");
                table.HasCheckConstraint("CK_OpeningStock_Location", "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_OpeningStock_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Quantity] AS decimal(18,3)) <= 1000000");
                table.HasCheckConstraint("CK_OpeningStock_UnitCost",
                    "CAST([UnitCost] AS decimal(18,2)) >= 0 AND CAST([UnitCost] AS decimal(18,2)) <= 1000000");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.VoucherId);
            entity.HasIndex(x => x.RequestId).IsUnique().HasFilter("[RequestId] IS NOT NULL");
            entity.HasOne<OpeningStockEntry>().WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.SiteId, x.MaterialId }).IsUnique().HasFilter("[SiteId] IS NOT NULL");
            entity.HasIndex(x => new { x.WarehouseId, x.MaterialId }).IsUnique().HasFilter("[WarehouseId] IS NOT NULL");
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.UnitCost).HasPrecision(18, 2);
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Site).WithMany()
                .HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Warehouse).WithMany()
                .HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Material).WithMany()
                .HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("StockMovements", table =>
            {
                table.HasCheckConstraint("CK_StockMovements_Location", "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL AND [Kind] = 1)");
                table.HasCheckConstraint("CK_StockMovements_AdjustmentVoucher", "([AdjustmentVoucherId] IS NULL OR ([Kind] = 1 AND [AdjustmentVoucherId] <> [Id] AND [AdjustmentRequestId] IS NULL)) AND ([AdjustmentRequestId] IS NULL OR [Kind] = 1)");
                table.HasCheckConstraint("CK_StockMovements_Kind", "[Kind] IN (1,2)");
                table.HasCheckConstraint("CK_StockMovements_IssueVoucher", "([IssueVoucherId] IS NULL OR ([Kind] = 2 AND [IssueVoucherId] <> [Id] AND [IssueRequestId] IS NULL)) AND ([IssueRequestId] IS NULL OR [Kind] = 2)");
                table.HasCheckConstraint("CK_StockMovements_IssueCost", "[IssueCost] IS NULL OR ([Kind] = 2 AND CAST([IssueCost] AS decimal(18,2)) >= 0)");
                table.HasCheckConstraint("CK_StockMovements_Change",
                    "CAST([QuantityChange] AS decimal(18,3)) <> 0 AND " +
                    "([Kind] = 1 OR CAST([QuantityChange] AS decimal(18,3)) < 0)");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Kind).HasConversion<int>();
            entity.Property(x => x.BookQuantity).HasPrecision(18, 3);
            entity.Property(x => x.QuantityChange).HasPrecision(18, 3);
            entity.Property(x => x.IssueCost).HasPrecision(18, 2);
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.WorkFront).HasMaxLength(150).IsRequired();
            entity.Property(x => x.IssuedTo).HasMaxLength(120).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasIndex(x => new { x.SiteId, x.MaterialId, x.Id });
            entity.HasIndex(x => new { x.Kind, x.Id });
            entity.HasIndex(x => new { x.WarehouseId, x.MaterialId, x.Id });
            entity.HasIndex(x => new { x.AdjustmentVoucherId, x.MaterialId }).IsUnique().HasFilter("[AdjustmentVoucherId] IS NOT NULL");
            entity.HasIndex(x => x.AdjustmentRequestId).IsUnique().HasFilter("[AdjustmentRequestId] IS NOT NULL");
            entity.HasOne<StockMovement>().WithMany().HasForeignKey(x => x.AdjustmentVoucherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.IssueVoucherId, x.MaterialId }).IsUnique().HasFilter("[IssueVoucherId] IS NOT NULL");
            entity.HasIndex(x => x.IssueRequestId).IsUnique().HasFilter("[IssueRequestId] IS NOT NULL");
            entity.HasOne<StockMovement>().WithMany().HasForeignKey(x => x.IssueVoucherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Site).WithMany()
                .HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Material).WithMany()
                .HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MaterialTransferVoucher>(entity =>
        {
            entity.ToTable("MaterialTransferVouchers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.RequestId).IsUnique();
        });

        modelBuilder.Entity<MaterialTransfer>(entity =>
        {
            entity.ToTable("MaterialTransfers", table =>
            {
                table.HasCheckConstraint("CK_MaterialTransfers_Source", "([FromSiteId] IS NOT NULL AND [FromWarehouseId] IS NULL) OR ([FromSiteId] IS NULL AND [FromWarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_MaterialTransfers_Destination", "([ToSiteId] IS NOT NULL AND [ToWarehouseId] IS NULL) OR ([ToSiteId] IS NULL AND [ToWarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_MaterialTransfers_Different", "([FromSiteId] IS NULL OR [ToSiteId] IS NULL OR [FromSiteId] <> [ToSiteId]) AND ([FromWarehouseId] IS NULL OR [ToWarehouseId] IS NULL OR [FromWarehouseId] <> [ToWarehouseId])");
                table.HasCheckConstraint("CK_MaterialTransfers_Quantity", "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([RemainingQuantity] AS decimal(18,3)) >= 0 AND CAST([RemainingQuantity] AS decimal(18,3)) <= CAST([Quantity] AS decimal(18,3))");
                table.HasCheckConstraint("CK_MaterialTransfers_Value", "CAST([Value] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) <= CAST([Value] AS decimal(18,2)) AND (CAST([RemainingQuantity] AS decimal(18,3)) > 0 OR CAST([RemainingValue] AS decimal(18,2)) = 0)");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.Value).HasPrecision(18, 2);
            entity.Property(x => x.RemainingQuantity).HasPrecision(18, 3);
            entity.Property(x => x.RemainingValue).HasPrecision(18, 2);
            entity.Property(x => x.Unit).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Remarks).HasMaxLength(200).IsRequired();
            entity.Property(x => x.DispatchedUtc).HasColumnType("datetime2");
            entity.HasIndex(x => x.RequestId).IsUnique();
            entity.HasIndex(x => new { x.VoucherId, x.MaterialId }).IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.HasOne(x => x.Voucher).WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.FromSiteId, x.MaterialId });
            entity.HasIndex(x => new { x.FromWarehouseId, x.MaterialId });
            entity.HasIndex(x => new { x.ToSiteId, x.MaterialId });
            entity.HasIndex(x => new { x.ToWarehouseId, x.MaterialId });
            entity.HasIndex(x => x.MaterialId);
            entity.HasIndex(x => x.DispatchedByUserId);
            entity.HasOne(x => x.FromSite).WithMany()
                .HasForeignKey(x => x.FromSiteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.FromWarehouse).WithMany()
                .HasForeignKey(x => x.FromWarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ToSite).WithMany()
                .HasForeignKey(x => x.ToSiteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ToWarehouse).WithMany()
                .HasForeignKey(x => x.ToWarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Material).WithMany()
                .HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.DispatchedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MaterialTransferEvent>(entity =>
        {
            entity.ToTable("MaterialTransferEvents", table =>
            {
                table.HasCheckConstraint("CK_MaterialTransferEvents_Kind", "[Kind] IN ('Received','Shortage','Damage')");
                table.HasCheckConstraint("CK_MaterialTransferEvents_QuantityValue", "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Value] AS decimal(18,2)) >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.Value).HasPrecision(18, 2);
            entity.Property(x => x.Remarks).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasIndex(x => x.RequestId).IsUnique();
            entity.HasIndex(x => x.TransferId);
            entity.HasIndex(x => x.PostedByUserId);
            entity.HasOne(x => x.Transfer).WithMany(x => x.Events)
                .HasForeignKey(x => x.TransferId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseInvoice>(entity =>
        {
            entity.ToTable("PurchaseInvoices", table =>
            {
                table.HasCheckConstraint("CK_PurchaseInvoices_Location", "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_PurchaseInvoices_Cancellation", "[CancelledUtc] IS NULL AND [CancelledByUserId] IS NULL AND [CancellationReason] IS NULL OR [CancelledUtc] IS NOT NULL AND [CancelledByUserId] IS NOT NULL AND [CancellationReason] IS NOT NULL");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.SupplierId, x.InvoiceNumber }).IsUnique().HasFilter("[CancelledUtc] IS NULL");
            entity.Property(x => x.CancellationReason).HasMaxLength(200);
            entity.Property(x => x.CancelledUtc).HasColumnType("datetime2");
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.CancelledByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.InvoiceNumber).HasMaxLength(60).IsRequired();
            entity.Property(x => x.InvoiceDate).HasColumnType("date");
            entity.Property(x => x.Notes).HasMaxLength(500).IsRequired();
            entity.Property(x => x.CreatedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Supplier).WithMany()
                .HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Site).WithMany()
                .HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Warehouse).WithMany()
                .HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchasePayment>(entity =>
        {
            entity.ToTable("PurchasePayments", table =>
            {
                table.HasCheckConstraint("CK_PurchasePayments_Amount", "CAST([Amount] AS decimal(18,2)) > 0");
                table.HasCheckConstraint("CK_PurchasePayments_Voucher", "[VoucherId] IS NULL OR [VoucherId] <> [Id]");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.PurchaseInvoiceId, x.Reference }).IsUnique();
            entity.HasIndex(x => new { x.VoucherId, x.PurchaseInvoiceId }).IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.HasOne<PurchasePayment>().WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.PaymentDate).HasColumnType("date");
            entity.Property(x => x.Method).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(300).IsRequired();
            entity.Property(x => x.RecordedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Invoice).WithMany(x => x.Payments)
                .HasForeignKey(x => x.PurchaseInvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.RecordedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseReturn>(entity =>
        {
            entity.ToTable("PurchaseReturns", table =>
            {
                table.HasCheckConstraint("CK_PurchaseReturns_Voucher", "[VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL)");
                table.HasCheckConstraint("CK_PurchaseReturns_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0");
                table.HasCheckConstraint("CK_PurchaseReturns_Amount",
                    "CAST([Amount] AS decimal(18,2)) >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasIndex(x => new { x.PurchaseInvoiceLineId, x.Id });
            entity.HasIndex(x => new { x.VoucherId, x.PurchaseInvoiceLineId }).IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.HasIndex(x => x.RequestId).IsUnique().HasFilter("[RequestId] IS NOT NULL");
            entity.HasOne<PurchaseReturn>().WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Line).WithMany(x => x.Returns)
                .HasForeignKey(x => x.PurchaseInvoiceLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseReceipt>(entity =>
        {
            entity.ToTable("PurchaseReceipts");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.ReceivedUtc).HasColumnType("datetime2");
            entity.HasIndex(x => x.PurchaseInvoiceId).IsUnique();
            entity.HasOne(x => x.Invoice).WithOne(x => x.Receipt)
                .HasForeignKey<PurchaseReceipt>(x => x.PurchaseInvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.ReceivedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseInvoiceLine>(entity =>
        {
            entity.ToTable("PurchaseInvoiceLines", table =>
            {
                table.HasCheckConstraint("CK_PurchaseLines_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0 AND " +
                    "CAST([Quantity] AS decimal(18,3)) <= 1000000");
                table.HasCheckConstraint("CK_PurchaseLines_Price",
                    "CAST([UnitPrice] AS decimal(18,2)) >= 0 AND " +
                    "CAST([UnitPrice] AS decimal(18,2)) <= 1000000");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.PurchaseInvoiceId, x.MaterialId }).IsUnique();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.Unit).HasMaxLength(30).IsRequired();
            entity.HasOne(x => x.PurchaseInvoice).WithMany(x => x.Lines)
                .HasForeignKey(x => x.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Material).WithMany()
                .HasForeignKey(x => x.MaterialId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RaBill>(entity =>
        {
            entity.ToTable("RaBills");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.ProjectId, x.BillNumber }).IsUnique();
            entity.Property(x => x.BillNumber).HasMaxLength(50).IsRequired();
            entity.Property(x => x.BillDate).HasColumnType("date");
            entity.Property(x => x.PeriodStart).HasColumnType("date");
            entity.Property(x => x.PeriodEnd).HasColumnType("date");
            entity.Property(x => x.Notes).HasMaxLength(500).IsRequired();
            entity.Property(x => x.CreatedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Project).WithMany()
                .HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CustomerCashEntry>(entity =>
        {
            entity.ToTable("CustomerCashEntries", table =>
            {
                table.HasCheckConstraint("CK_CustomerCashEntries_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_CustomerCashEntries_Direction", "[Direction] IN ('In','Out')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.RequestId).IsUnique();
            entity.HasIndex(x => x.CustomerId);
            entity.HasIndex(x => x.ProjectId);
            entity.HasIndex(x => x.MoneyAccountId);
            entity.HasIndex(x => x.PostedByUserId);
            entity.Property(x => x.Direction).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.EntryDate).HasColumnType("date");
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(300).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Customer).WithMany()
                .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Project).WithMany()
                .HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.MoneyAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupplierCashEntry>(entity =>
        {
            entity.ToTable("SupplierCashEntries", table =>
            {
                table.HasCheckConstraint("CK_SupplierCashEntries_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_SupplierCashEntries_Direction", "[Direction] IN ('In','Out')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.RequestId).IsUnique();
            entity.HasIndex(x => x.SupplierId);
            entity.HasIndex(x => x.MoneyAccountId);
            entity.HasIndex(x => x.PostedByUserId);
            entity.Property(x => x.Direction).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.EntryDate).HasColumnType("date");
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(300).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Supplier).WithMany()
                .HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.MoneyAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CustomerReceiptReversal>(entity =>
        {
            entity.ToTable("CustomerReceiptReversals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.CustomerReceiptId).IsUnique();
            entity.HasIndex(x => x.PostedByUserId);
            entity.Property(x => x.ReversalDate).HasColumnType("date");
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Receipt).WithOne(x => x.Reversal)
                .HasForeignKey<CustomerReceiptReversal>(x => x.CustomerReceiptId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CustomerReceipt>(entity =>
        {
            entity.ToTable("CustomerReceipts", table =>
            {
                table.HasCheckConstraint("CK_CustomerReceipts_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_CustomerReceipts_Voucher", "[VoucherId] IS NULL OR [VoucherId] <> [Id]");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Reference).IsUnique().HasFilter("[VoucherId] IS NULL");
            entity.HasIndex(x => new { x.VoucherId, x.RaBillIssueId }).IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.HasOne<CustomerReceipt>().WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.RaBillIssueId);
            entity.HasIndex(x => x.MoneyAccountId);
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ReceiptDate).HasColumnType("date");
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Notes).HasMaxLength(300).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Issue).WithMany(x => x.Receipts)
                .HasForeignKey(x => x.RaBillIssueId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.MoneyAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupplierPaymentReversal>(entity =>
        {
            entity.ToTable("SupplierPaymentReversals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.PurchasePaymentId).IsUnique();
            entity.HasIndex(x => x.PostedByUserId);
            entity.Property(x => x.ReversalDate).HasColumnType("date");
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Payment).WithOne(x => x.Reversal)
                .HasForeignKey<SupplierPaymentReversal>(x => x.PurchasePaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupplierPaymentAllocation>(entity =>
        {
            entity.ToTable("SupplierPaymentAllocations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.PurchasePaymentId).IsUnique();
            entity.HasIndex(x => x.MoneyAccountId);
            entity.Property(x => x.AllocatedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Payment).WithOne(x => x.Allocation)
                .HasForeignKey<SupplierPaymentAllocation>(x => x.PurchasePaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.MoneyAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.AllocatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BankStatementEntry>(entity =>
        {
            entity.ToTable("BankStatementEntries", table =>
                table.HasCheckConstraint("CK_BankStatementEntries_Amount", "[Amount] > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.BankAccountId, x.Reference }).IsUnique();
            entity.HasIndex(x => new { x.BankAccountId, x.MatchedSourceKind, x.MatchedSourceId })
                .IsUnique().HasFilter("[MatchedSourceKind] IS NOT NULL AND [MatchedSourceId] IS NOT NULL");
            entity.Property(x => x.TransactionDate).HasColumnType("date");
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Direction).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.MatchedSourceKind).HasMaxLength(40);
            entity.Property(x => x.CreatedUtc).HasColumnType("datetime2");
            entity.Property(x => x.MatchedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.BankAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.MatchedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProjectFinancialEvent>(entity =>
        {
            entity.ToTable("ProjectFinancialEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.ProjectId);
            entity.HasIndex(x => x.PerformedByUserId);
            entity.Property(x => x.Action).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PerformedUtc).HasColumnType("datetime2");
            entity.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PerformedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BankStatementMatchAudit>(entity =>
        {
            entity.ToTable("BankStatementMatchAudits");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.BankStatementEntryId);
            entity.HasIndex(x => x.PerformedByUserId);
            entity.Property(x => x.Action).HasMaxLength(20).IsRequired();
            entity.Property(x => x.SourceKind).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PerformedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Entry).WithMany()
                .HasForeignKey(x => x.BankStatementEntryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PerformedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BankStatementClosing>(entity =>
        {
            entity.ToTable("BankStatementClosings", table =>
                table.HasCheckConstraint("CK_BankStatementClosings_Balance", "[ClosingBalance] >= 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.BankAccountId, x.ClosingDate }).IsUnique();
            entity.Property(x => x.ClosingDate).HasColumnType("date");
            entity.Property(x => x.ClosingBalance).HasPrecision(18, 2);
            entity.Property(x => x.RecordedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Account).WithMany()
                .HasForeignKey(x => x.BankAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InvoiceTaxPosting>(entity =>
        {
            entity.ToTable("InvoiceTaxPostings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.DocumentType, x.DocumentId }).IsUnique();
            entity.HasIndex(x => x.InvoiceDate);
            entity.Property(x => x.DocumentType).HasMaxLength(20).IsRequired();
            entity.Property(x => x.InvoiceDate).HasColumnType("date");
            entity.Property(x => x.InvoiceNumber).HasMaxLength(60).IsRequired();
            entity.Property(x => x.SellerGstin).HasMaxLength(15).IsRequired();
            entity.Property(x => x.BuyerGstin).HasMaxLength(15).IsRequired();
            entity.Property(x => x.SellerStateCode).HasMaxLength(2).IsRequired();
            entity.Property(x => x.PlaceOfSupplyStateCode).HasMaxLength(2).IsRequired();
            entity.Property(x => x.TaxMode).HasMaxLength(20).IsRequired();
            entity.Property(x => x.TdsSection).HasMaxLength(60).IsRequired();
            entity.Property(x => x.TdsRate).HasPrecision(7, 3);
            entity.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            entity.Property(x => x.Cgst).HasPrecision(18, 2);
            entity.Property(x => x.Sgst).HasPrecision(18, 2);
            entity.Property(x => x.Igst).HasPrecision(18, 2);
            entity.Property(x => x.GstTotal).HasPrecision(18, 2);
            entity.Property(x => x.InvoiceTotal).HasPrecision(18, 2);
            entity.Property(x => x.EstimatedTds).HasPrecision(18, 2);
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InvoiceTaxLine>(entity =>
        {
            entity.ToTable("InvoiceTaxLines");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.InvoiceTaxPostingId, x.SourceLineId }).IsUnique();
            entity.Property(x => x.HsnSac).HasMaxLength(8).IsRequired();
            entity.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            entity.Property(x => x.GstRate).HasPrecision(7, 3);
            entity.Property(x => x.Cgst).HasPrecision(18, 2);
            entity.Property(x => x.Sgst).HasPrecision(18, 2);
            entity.Property(x => x.Igst).HasPrecision(18, 2);
            entity.HasOne(x => x.Posting).WithMany(x => x.Lines)
                .HasForeignKey(x => x.InvoiceTaxPostingId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<InvoiceTaxAdjustment>(entity =>
        {
            entity.ToTable("InvoiceTaxAdjustments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.SourceType, x.SourceId }).IsUnique();
            entity.HasIndex(x => x.InvoiceTaxPostingId);
            entity.Property(x => x.SourceType).HasMaxLength(20).IsRequired();
            entity.Property(x => x.SourceNumber).HasMaxLength(60).IsRequired();
            entity.Property(x => x.AdjustmentDate).HasColumnType("date");
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            entity.Property(x => x.Cgst).HasPrecision(18, 2);
            entity.Property(x => x.Sgst).HasPrecision(18, 2);
            entity.Property(x => x.Igst).HasPrecision(18, 2);
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Posting).WithMany()
                .HasForeignKey(x => x.InvoiceTaxPostingId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InvoiceTaxAdjustmentLine>(entity =>
        {
            entity.ToTable("InvoiceTaxAdjustmentLines");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => new { x.InvoiceTaxAdjustmentId, x.SourceLineId })
                .IsUnique();
            entity.Property(x => x.TaxableAmount).HasPrecision(18, 2);
            entity.Property(x => x.Cgst).HasPrecision(18, 2);
            entity.Property(x => x.Sgst).HasPrecision(18, 2);
            entity.Property(x => x.Igst).HasPrecision(18, 2);
            entity.HasOne(x => x.Adjustment).WithMany(x => x.Lines)
                .HasForeignKey(x => x.InvoiceTaxAdjustmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupplierTdsWithholding>(entity =>
        {
            entity.ToTable("SupplierTdsWithholdings");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.PurchaseInvoiceId).IsUnique();
            entity.HasIndex(x => x.InvoiceTaxPostingId).IsUnique();
            entity.HasIndex(x => x.Reference).IsUnique();
            entity.Property(x => x.DeductionDate).HasColumnType("date");
            entity.Property(x => x.Reference).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Section).HasMaxLength(60).IsRequired();
            entity.Property(x => x.TaxableBase).HasPrecision(18, 2);
            entity.Property(x => x.Rate).HasPrecision(7, 3);
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Invoice).WithOne(x => x.Withholding)
                .HasForeignKey<SupplierTdsWithholding>(x => x.PurchaseInvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.TaxPosting).WithMany()
                .HasForeignKey(x => x.InvoiceTaxPostingId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MoneyAccount>(entity =>
        {
            entity.ToTable("MoneyAccounts", table =>
            {
                table.HasCheckConstraint("CK_MoneyAccounts_Type", "[Type] IN (1,2)");
                table.HasCheckConstraint("CK_MoneyAccounts_OpeningBalance",
                    "[OpeningBalance] >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Type).HasConversion<int>();
            entity.Property(x => x.BankName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.AccountLast4).HasMaxLength(4).IsRequired();
            entity.Property(x => x.OpeningDate).HasColumnType("date");
            entity.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.Property(x => x.CreatedUtc).HasColumnType("datetime2");
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MoneyTransfer>(entity =>
        {
            entity.ToTable("MoneyTransfers", table =>
            {
                table.HasCheckConstraint("CK_MoneyTransfers_DifferentAccounts",
                    "[FromAccountId] <> [ToAccountId]");
                table.HasCheckConstraint("CK_MoneyTransfers_Amount", "[Amount] > 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Reference).IsUnique();
            entity.HasIndex(x => x.FromAccountId);
            entity.HasIndex(x => x.ToAccountId);
            entity.Property(x => x.Reference).HasMaxLength(80).IsRequired();
            entity.Property(x => x.TransferDate).HasColumnType("date");
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Notes).HasMaxLength(300).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.FromAccount).WithMany()
                .HasForeignKey(x => x.FromAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.ToAccount).WithMany()
                .HasForeignKey(x => x.ToAccountId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesCreditNote>(entity =>
        {
            entity.ToTable("SalesCreditNotes", table =>
                table.HasCheckConstraint("CK_SalesCreditNotes_Amount",
                    "[Amount] > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.CreditNumber).IsUnique();
            entity.HasIndex(x => x.RaBillIssueId);
            entity.Property(x => x.CreditNumber).HasMaxLength(50).IsRequired();
            entity.Property(x => x.CreditDate).HasColumnType("date");
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Reason).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PostedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.Issue).WithMany(x => x.CreditNotes)
                .HasForeignKey(x => x.RaBillIssueId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.PostedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RaBillIssue>(entity =>
        {
            entity.ToTable("RaBillIssues", table =>
                table.HasCheckConstraint("CK_RaBillIssues_Amount", "[Amount] > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.RaBillId).IsUnique();
            entity.HasIndex(x => x.CustomerId);
            entity.Property(x => x.CustomerName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.IssuedUtc).HasColumnType("datetime2");
            entity.HasOne(x => x.RaBill).WithOne(x => x.Issue)
                .HasForeignKey<RaBillIssue>(x => x.RaBillId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Customer).WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AppUser>().WithMany()
                .HasForeignKey(x => x.IssuedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RaBillLine>(entity =>
        {
            entity.ToTable("RaBillLines", table =>
            {
                table.HasCheckConstraint("CK_RaBillLines_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0");
                table.HasCheckConstraint("CK_RaBillLines_Rate",
                    "CAST([Rate] AS decimal(18,2)) >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.RaBillId);
            entity.Property(x => x.Description).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Unit).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Quantity).HasPrecision(18, 3);
            entity.Property(x => x.Rate).HasPrecision(18, 2);
            entity.HasOne(x => x.RaBill).WithMany(x => x.Lines)
                .HasForeignKey(x => x.RaBillId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MaterialClassification>(entity =>
        {
            entity.ToTable("MaterialClassifications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Level).HasMaxLength(20).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasOne<MaterialClassification>().WithMany()
                .HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MaterialUnit>(entity =>
        {
            entity.ToTable("MaterialUnits");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Symbol).HasMaxLength(20).IsRequired();
            entity.Property(x => x.UnitType).HasMaxLength(30).IsRequired();
            entity.Property(x => x.IsActive).HasDefaultValue(true);
            entity.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<Material>(entity =>
        {
            entity.ToTable("Materials", table =>
            {
                table.HasCheckConstraint("CK_Materials_StandardRate", "[StandardRate] >= 0");
                table.HasCheckConstraint("CK_Materials_ReorderLevel", "[ReorderLevel] >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Code).HasMaxLength(30).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Unit).HasMaxLength(30).IsRequired();
            entity.HasOne<MaterialClassification>().WithMany()
                .HasForeignKey(x => x.ClassificationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MaterialUnit>().WithMany()
                .HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.StandardRate).HasPrecision(18, 2);
            entity.Property(x => x.ReorderLevel).HasPrecision(18, 3);
            entity.Property(x => x.IsActive).HasDefaultValue(true);
        });
    }
}

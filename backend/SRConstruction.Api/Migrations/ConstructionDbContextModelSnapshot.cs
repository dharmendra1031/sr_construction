using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using SRConstruction.Api.Data;

#nullable disable

namespace SRConstruction.Api.Migrations;

[DbContext(typeof(ConstructionDbContext))]
public partial class ConstructionDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.15")
            .HasAnnotation("Relational:MaxIdentifierLength", 128);

        SqlServerModelBuilderExtensions.UseIdentityColumns(modelBuilder);


        modelBuilder.Entity("SRConstruction.Api.Entities.AppUser", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<int>("AccessFailedCount").HasColumnType("int");
            entity.Property<string>("ConcurrencyStamp").IsConcurrencyToken().HasColumnType("nvarchar(max)");
            entity.Property<DateTime>("CreatedUtc").HasColumnType("datetime2");
            entity.Property<string>("Email").HasMaxLength(256).HasColumnType("nvarchar(256)");
            entity.Property<bool>("EmailConfirmed").HasColumnType("bit");
            entity.Property<string>("FullName").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.Property<bool>("LockoutEnabled").HasColumnType("bit");
            entity.Property<DateTimeOffset?>("LockoutEnd").HasColumnType("datetimeoffset");
            entity.Property<string>("NormalizedEmail").HasMaxLength(256).HasColumnType("nvarchar(256)");
            entity.Property<string>("NormalizedUserName").HasMaxLength(256).HasColumnType("nvarchar(256)");
            entity.Property<string>("PasswordHash").HasColumnType("nvarchar(max)");
            entity.Property<string>("PhoneNumber").HasColumnType("nvarchar(max)");
            entity.Property<bool>("PhoneNumberConfirmed").HasColumnType("bit");
            entity.Property<string>("Role").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("SecurityStamp").HasColumnType("nvarchar(max)");
            entity.Property<bool>("TwoFactorEnabled").HasColumnType("bit");
            entity.Property<string>("UserName").HasMaxLength(256).HasColumnType("nvarchar(256)");
            entity.HasKey("Id");
            entity.HasIndex("NormalizedEmail").HasDatabaseName("EmailIndex");
            entity.HasIndex("NormalizedUserName").IsUnique()
                .HasDatabaseName("UserNameIndex").HasFilter("[NormalizedUserName] IS NOT NULL");
            entity.ToTable("AspNetUsers", table =>
                table.HasCheckConstraint("CK_AspNetUsers_Role",
                    "[Role] IN ('Admin','ProjectManager','StoreKeeper','Accountant','Viewer')"));
        });

        modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserClaim<int>", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<string>("ClaimType").HasColumnType("nvarchar(max)");
            entity.Property<string>("ClaimValue").HasColumnType("nvarchar(max)");
            entity.Property<int>("UserId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("UserId");
            entity.ToTable("AspNetUserClaims");
        });

        modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserLogin<int>", entity =>
        {
            entity.Property<string>("LoginProvider").HasMaxLength(128).HasColumnType("nvarchar(128)");
            entity.Property<string>("ProviderKey").HasMaxLength(128).HasColumnType("nvarchar(128)");
            entity.Property<string>("ProviderDisplayName").HasColumnType("nvarchar(max)");
            entity.Property<int>("UserId").HasColumnType("int");
            entity.HasKey("LoginProvider", "ProviderKey");
            entity.HasIndex("UserId");
            entity.ToTable("AspNetUserLogins");
        });

        modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserToken<int>", entity =>
        {
            entity.Property<int>("UserId").HasColumnType("int");
            entity.Property<string>("LoginProvider").HasMaxLength(128).HasColumnType("nvarchar(128)");
            entity.Property<string>("Name").HasMaxLength(128).HasColumnType("nvarchar(128)");
            entity.Property<string>("Value").HasColumnType("nvarchar(max)");
            entity.HasKey("UserId", "LoginProvider", "Name");
            entity.ToTable("AspNetUserTokens");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialClassification", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(80).HasColumnType("nvarchar(80)");
            entity.Property<string>("Level").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<int?>("ParentId").HasColumnType("int");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.HasIndex("ParentId");
            entity.ToTable("MaterialClassifications");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialUnit", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(80).HasColumnType("nvarchar(80)");
            entity.Property<string>("Symbol").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<string>("UnitType").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.ToTable("MaterialUnits");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Material", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("Category").IsRequired().HasMaxLength(80).HasColumnType("nvarchar(80)");
            entity.Property<string>("Unit").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<int?>("ClassificationId").HasColumnType("int");
            entity.Property<int?>("UnitId").HasColumnType("int");
            entity.Property<decimal>("StandardRate").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("ReorderLevel").HasPrecision(18, 3).HasColumnType("decimal(18,3)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.HasIndex("ClassificationId");
            entity.HasIndex("UnitId");
            entity.ToTable("Materials", table =>
            {
                table.HasCheckConstraint("CK_Materials_StandardRate", "[StandardRate] >= 0");
                table.HasCheckConstraint("CK_Materials_ReorderLevel", "[ReorderLevel] >= 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MoneyAccount", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("AccountLast4").IsRequired().HasMaxLength(4)
                .HasColumnType("nvarchar(4)");
            entity.Property<string>("BankName").IsRequired().HasMaxLength(120)
                .HasColumnType("nvarchar(120)");
            entity.Property<string>("Code").IsRequired().HasMaxLength(30)
                .HasColumnType("nvarchar(30)");
            entity.Property<int>("CreatedByUserId").HasColumnType("int");
            entity.Property<DateTime>("CreatedUtc").HasColumnType("datetime2");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd()
                .HasColumnType("bit").HasDefaultValue(true);
            entity.Property<string>("Name").IsRequired().HasMaxLength(150)
                .HasColumnType("nvarchar(150)");
            entity.Property<decimal>("OpeningBalance").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<DateOnly>("OpeningDate").HasColumnType("date");
            entity.Property<int>("Type").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.HasIndex("CreatedByUserId");
            entity.ToTable("MoneyAccounts", table =>
            {
                table.HasCheckConstraint("CK_MoneyAccounts_Type", "[Type] IN (1,2)");
                table.HasCheckConstraint("CK_MoneyAccounts_OpeningBalance",
                    "[OpeningBalance] >= 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MoneyTransfer", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<int>("FromAccountId").HasColumnType("int");
            entity.Property<string>("Notes").IsRequired().HasMaxLength(300)
                .HasColumnType("nvarchar(300)");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<string>("Reference").IsRequired().HasMaxLength(80)
                .HasColumnType("nvarchar(80)");
            entity.Property<int>("ToAccountId").HasColumnType("int");
            entity.Property<DateOnly>("TransferDate").HasColumnType("date");
            entity.HasKey("Id");
            entity.HasIndex("FromAccountId");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("Reference").IsUnique();
            entity.HasIndex("ToAccountId");
            entity.ToTable("MoneyTransfers", table =>
            {
                table.HasCheckConstraint("CK_MoneyTransfers_DifferentAccounts",
                    "[FromAccountId] <> [ToAccountId]");
                table.HasCheckConstraint("CK_MoneyTransfers_Amount", "[Amount] > 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.OpeningStockEntry", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<int>("MaterialId").HasColumnType("int");
            entity.Property<int?>("VoucherId").HasColumnType("int");
            entity.Property<Guid?>("RequestId").HasColumnType("uniqueidentifier");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<decimal>("Quantity").HasPrecision(18, 3)
                .HasColumnType("decimal(18,3)");
            entity.Property<int?>("SiteId").HasColumnType("int");
            entity.Property<int?>("WarehouseId").HasColumnType("int");
            entity.Property<decimal>("UnitCost").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.HasKey("Id");
            entity.HasIndex("MaterialId");
            entity.HasIndex("VoucherId");
            entity.HasIndex("RequestId").IsUnique().HasFilter("[RequestId] IS NOT NULL");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("SiteId", "MaterialId").IsUnique().HasFilter("[SiteId] IS NOT NULL");
            entity.HasIndex("WarehouseId", "MaterialId").IsUnique().HasFilter("[WarehouseId] IS NOT NULL");
            entity.ToTable("OpeningStockEntries", table =>
            {
                table.HasCheckConstraint("CK_OpeningStock_Voucher", "[VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL)");
                table.HasCheckConstraint("CK_OpeningStock_Location", "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_OpeningStock_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Quantity] AS decimal(18,3)) <= 1000000");
                table.HasCheckConstraint("CK_OpeningStock_UnitCost",
                    "CAST([UnitCost] AS decimal(18,2)) >= 0 AND CAST([UnitCost] AS decimal(18,2)) <= 1000000");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Project", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<int>("CustomerId").HasColumnType("int");
            entity.HasIndex("CustomerId");
            entity.Property<string>("Location").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<string>("ManagerName").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<decimal>("ContractValue").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("ProgressPercentage").HasPrecision(5, 2).HasColumnType("decimal(5,2)");
            entity.Property<DateTime?>("FinanciallyClosedUtc").HasColumnType("datetime2");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.ToTable("Projects", table =>
            {
                table.HasCheckConstraint("CK_Projects_ContractValue", "[ContractValue] >= 0");
                table.HasCheckConstraint("CK_Projects_Progress", "[ProgressPercentage] >= 0 AND [ProgressPercentage] <= 100");
                table.HasCheckConstraint("CK_Projects_FinanciallyClosed", "[FinanciallyClosedUtc] IS NULL OR [IsActive] = 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialTransferVoucher", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<Guid>("RequestId").HasColumnType("uniqueidentifier");
            entity.HasKey("Id");
            entity.HasIndex("RequestId").IsUnique();
            entity.ToTable("MaterialTransferVouchers");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialTransfer", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<Guid>("RequestId").HasColumnType("uniqueidentifier");
            entity.Property<int?>("VoucherId").HasColumnType("int");
            entity.Property<int?>("FromSiteId").HasColumnType("int");
            entity.Property<int?>("FromWarehouseId").HasColumnType("int");
            entity.Property<int?>("ToSiteId").HasColumnType("int");
            entity.Property<int?>("ToWarehouseId").HasColumnType("int");
            entity.Property<int>("MaterialId").HasColumnType("int");
            entity.Property<decimal>("Quantity").HasPrecision(18, 3).HasColumnType("decimal(18,3)");
            entity.Property<decimal>("Value").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("RemainingQuantity").HasPrecision(18, 3).HasColumnType("decimal(18,3)");
            entity.Property<decimal>("RemainingValue").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<string>("Unit").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Remarks").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<DateTime>("DispatchedUtc").HasColumnType("datetime2");
            entity.Property<int>("DispatchedByUserId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("RequestId").IsUnique();
            entity.HasIndex("VoucherId", "MaterialId").IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.HasIndex("FromSiteId", "MaterialId");
            entity.HasIndex("FromWarehouseId", "MaterialId");
            entity.HasIndex("ToSiteId", "MaterialId");
            entity.HasIndex("ToWarehouseId", "MaterialId");
            entity.HasIndex("MaterialId");
            entity.HasIndex("DispatchedByUserId");
            entity.ToTable("MaterialTransfers", table =>
            {
                table.HasCheckConstraint("CK_MaterialTransfers_Source", "([FromSiteId] IS NOT NULL AND [FromWarehouseId] IS NULL) OR ([FromSiteId] IS NULL AND [FromWarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_MaterialTransfers_Destination", "([ToSiteId] IS NOT NULL AND [ToWarehouseId] IS NULL) OR ([ToSiteId] IS NULL AND [ToWarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_MaterialTransfers_Different", "([FromSiteId] IS NULL OR [ToSiteId] IS NULL OR [FromSiteId] <> [ToSiteId]) AND ([FromWarehouseId] IS NULL OR [ToWarehouseId] IS NULL OR [FromWarehouseId] <> [ToWarehouseId])");
                table.HasCheckConstraint("CK_MaterialTransfers_Quantity", "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([RemainingQuantity] AS decimal(18,3)) >= 0 AND CAST([RemainingQuantity] AS decimal(18,3)) <= CAST([Quantity] AS decimal(18,3))");
                table.HasCheckConstraint("CK_MaterialTransfers_Value", "CAST([Value] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) <= CAST([Value] AS decimal(18,2)) AND (CAST([RemainingQuantity] AS decimal(18,3)) > 0 OR CAST([RemainingValue] AS decimal(18,2)) = 0)");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialTransferEvent", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<int>("TransferId").HasColumnType("int");
            entity.Property<Guid>("RequestId").HasColumnType("uniqueidentifier");
            entity.Property<string>("Kind").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<decimal>("Quantity").HasPrecision(18, 3).HasColumnType("decimal(18,3)");
            entity.Property<decimal>("Value").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<string>("Remarks").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("RequestId").IsUnique();
            entity.HasIndex("TransferId");
            entity.HasIndex("PostedByUserId");
            entity.ToTable("MaterialTransferEvents", table =>
            {
                table.HasCheckConstraint("CK_MaterialTransferEvents_Kind", "[Kind] IN ('Received','Shortage','Damage')");
                table.HasCheckConstraint("CK_MaterialTransferEvents_QuantityValue", "CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Value] AS decimal(18,2)) >= 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.StockMovement", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<decimal>("BookQuantity").HasPrecision(18, 3)
                .HasColumnType("decimal(18,3)");
            entity.Property<string>("IssuedTo").IsRequired().HasMaxLength(120)
                .HasColumnType("nvarchar(120)");
            entity.Property<int?>("IssueVoucherId").HasColumnType("int");
            entity.Property<Guid?>("IssueRequestId").HasColumnType("uniqueidentifier");
            entity.Property<int>("Kind").HasColumnType("int");
            entity.Property<int>("MaterialId").HasColumnType("int");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<decimal?>("IssueCost").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("QuantityChange").HasPrecision(18, 3)
                .HasColumnType("decimal(18,3)");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200)
                .HasColumnType("nvarchar(200)");
            entity.Property<int?>("SiteId").HasColumnType("int");
            entity.Property<int?>("WarehouseId").HasColumnType("int");
            entity.Property<int?>("AdjustmentVoucherId").HasColumnType("int");
            entity.Property<Guid?>("AdjustmentRequestId").HasColumnType("uniqueidentifier");
            entity.Property<string>("WorkFront").IsRequired().HasMaxLength(150)
                .HasColumnType("nvarchar(150)");
            entity.HasKey("Id");
            entity.HasIndex("Kind", "Id");
            entity.HasIndex("WarehouseId", "MaterialId", "Id");
            entity.HasIndex("AdjustmentVoucherId", "MaterialId").IsUnique().HasFilter("[AdjustmentVoucherId] IS NOT NULL");
            entity.HasIndex("AdjustmentRequestId").IsUnique().HasFilter("[AdjustmentRequestId] IS NOT NULL");
            entity.HasIndex("IssueVoucherId", "MaterialId").IsUnique().HasFilter("[IssueVoucherId] IS NOT NULL");
            entity.HasIndex("IssueRequestId").IsUnique().HasFilter("[IssueRequestId] IS NOT NULL");
            entity.HasIndex("MaterialId");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("SiteId", "MaterialId", "Id");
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
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.BankStatementEntry", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("BankAccountId").HasColumnType("int");
            entity.Property<int>("CreatedByUserId").HasColumnType("int");
            entity.Property<DateTime>("CreatedUtc").HasColumnType("datetime2");
            entity.Property<string>("Description").IsRequired().HasMaxLength(300).HasColumnType("nvarchar(300)");
            entity.Property<string>("Direction").IsRequired().HasMaxLength(3).HasColumnType("nvarchar(3)");
            entity.Property<int?>("MatchedByUserId").HasColumnType("int");
            entity.Property<int?>("MatchedSourceId").HasColumnType("int");
            entity.Property<string>("MatchedSourceKind").HasMaxLength(40).HasColumnType("nvarchar(40)");
            entity.Property<DateTime?>("MatchedUtc").HasColumnType("datetime2");
            entity.Property<string>("Reference").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            entity.Property<DateOnly>("TransactionDate").HasColumnType("date");
            entity.HasKey("Id");
            entity.HasIndex("BankAccountId", "Reference").IsUnique();
            entity.HasIndex("BankAccountId", "MatchedSourceKind", "MatchedSourceId")
                .IsUnique().HasFilter("[MatchedSourceKind] IS NOT NULL AND [MatchedSourceId] IS NOT NULL");
            entity.HasIndex("CreatedByUserId");
            entity.HasIndex("MatchedByUserId");
            entity.ToTable("BankStatementEntries", table =>
                table.HasCheckConstraint("CK_BankStatementEntries_Amount", "[Amount] > 0"));
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.ProjectFinancialEvent", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<string>("Action").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<int>("ProjectId").HasColumnType("int");
            entity.Property<int>("PerformedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PerformedUtc").HasColumnType("datetime2");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.HasKey("Id");
            entity.HasIndex("ProjectId");
            entity.HasIndex("PerformedByUserId");
            entity.ToTable("ProjectFinancialEvents");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.BankStatementMatchAudit", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<string>("Action").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<int>("BankStatementEntryId").HasColumnType("int");
            entity.Property<DateTime>("PerformedUtc").HasColumnType("datetime2");
            entity.Property<int>("PerformedByUserId").HasColumnType("int");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<string>("SourceKind").IsRequired().HasMaxLength(40).HasColumnType("nvarchar(40)");
            entity.Property<int>("SourceId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("BankStatementEntryId");
            entity.HasIndex("PerformedByUserId");
            entity.ToTable("BankStatementMatchAudits");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.BankStatementClosing", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<int>("BankAccountId").HasColumnType("int");
            entity.Property<decimal>("ClosingBalance").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<DateOnly>("ClosingDate").HasColumnType("date");
            entity.Property<int>("RecordedByUserId").HasColumnType("int");
            entity.Property<DateTime>("RecordedUtc").HasColumnType("datetime2");
            entity.HasKey("Id");
            entity.HasIndex("BankAccountId", "ClosingDate").IsUnique();
            entity.HasIndex("RecordedByUserId");
            entity.ToTable("BankStatementClosings", table =>
                table.HasCheckConstraint("CK_BankStatementClosings_Balance", "[ClosingBalance] >= 0"));
        });


        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxAdjustment", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<DateOnly>("AdjustmentDate").HasColumnType("date");
            entity.Property<decimal>("Cgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("Igst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("InvoiceTaxPostingId").HasColumnType("int");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<decimal>("Sgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("SourceId").HasColumnType("int");
            entity.Property<string>("SourceNumber").IsRequired().HasMaxLength(60).HasColumnType("nvarchar(60)");
            entity.Property<string>("SourceType").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<decimal>("TaxableAmount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.HasKey("Id");
            entity.HasIndex("InvoiceTaxPostingId");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("SourceType", "SourceId").IsUnique();
            entity.ToTable("InvoiceTaxAdjustments");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxAdjustmentLine", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<decimal>("Cgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("Igst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("InvoiceTaxAdjustmentId").HasColumnType("int");
            entity.Property<decimal>("Sgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("SourceLineId").HasColumnType("int");
            entity.Property<decimal>("TaxableAmount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.HasKey("Id");
            entity.HasIndex("InvoiceTaxAdjustmentId", "SourceLineId").IsUnique();
            entity.ToTable("InvoiceTaxAdjustmentLines");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierTdsWithholding", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<DateOnly>("DeductionDate").HasColumnType("date");
            entity.Property<int>("InvoiceTaxPostingId").HasColumnType("int");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<int>("PurchaseInvoiceId").HasColumnType("int");
            entity.Property<decimal>("Rate").HasPrecision(7, 3).HasColumnType("decimal(7,3)");
            entity.Property<string>("Reference").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            entity.Property<string>("Section").IsRequired().HasMaxLength(60).HasColumnType("nvarchar(60)");
            entity.Property<decimal>("TaxableBase").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.HasKey("Id");
            entity.HasIndex("InvoiceTaxPostingId").IsUnique();
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("PurchaseInvoiceId").IsUnique();
            entity.HasIndex("Reference").IsUnique();
            entity.ToTable("SupplierTdsWithholdings");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxPosting", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<string>("BuyerGstin").IsRequired().HasMaxLength(15).HasColumnType("nvarchar(15)");
            entity.Property<decimal>("Cgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<string>("DocumentType").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<int>("DocumentId").HasColumnType("int");
            entity.Property<decimal>("EstimatedTds").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("GstTotal").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("Igst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<DateOnly>("InvoiceDate").HasColumnType("date");
            entity.Property<string>("InvoiceNumber").IsRequired().HasMaxLength(60).HasColumnType("nvarchar(60)");
            entity.Property<decimal>("InvoiceTotal").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<string>("PlaceOfSupplyStateCode").IsRequired().HasMaxLength(2).HasColumnType("nvarchar(2)");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<string>("SellerGstin").IsRequired().HasMaxLength(15).HasColumnType("nvarchar(15)");
            entity.Property<string>("SellerStateCode").IsRequired().HasMaxLength(2).HasColumnType("nvarchar(2)");
            entity.Property<decimal>("Sgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("TaxableAmount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<string>("TaxMode").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<decimal>("TdsRate").HasPrecision(7, 3).HasColumnType("decimal(7,3)");
            entity.Property<string>("TdsSection").IsRequired().HasMaxLength(60).HasColumnType("nvarchar(60)");
            entity.HasKey("Id");
            entity.HasIndex("DocumentType", "DocumentId").IsUnique();
            entity.HasIndex("InvoiceDate");
            entity.HasIndex("PostedByUserId");
            entity.ToTable("InvoiceTaxPostings");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxLine", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<decimal>("Cgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("GstRate").HasPrecision(7, 3).HasColumnType("decimal(7,3)");
            entity.Property<string>("HsnSac").IsRequired().HasMaxLength(8).HasColumnType("nvarchar(8)");
            entity.Property<decimal>("Igst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("InvoiceTaxPostingId").HasColumnType("int");
            entity.Property<decimal>("Sgst").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("SourceLineId").HasColumnType("int");
            entity.Property<decimal>("TaxableAmount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.HasKey("Id");
            entity.HasIndex("InvoiceTaxPostingId", "SourceLineId").IsUnique();
            entity.ToTable("InvoiceTaxLines");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.CustomerCashEntry", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("CustomerId").HasColumnType("int");
            entity.Property<string>("Direction").IsRequired().HasMaxLength(3).HasColumnType("nvarchar(3)");
            entity.Property<DateOnly>("EntryDate").HasColumnType("date");
            entity.Property<int>("MoneyAccountId").HasColumnType("int");
            entity.Property<int?>("ProjectId").HasColumnType("int");
            entity.Property<string>("Notes").IsRequired().HasMaxLength(300).HasColumnType("nvarchar(300)");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<string>("Reference").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            entity.Property<Guid>("RequestId").HasColumnType("uniqueidentifier");
            entity.HasKey("Id");
            entity.HasIndex("CustomerId");
            entity.HasIndex("MoneyAccountId");
            entity.HasIndex("ProjectId");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("RequestId").IsUnique();
            entity.ToTable("CustomerCashEntries", table =>
            {
                table.HasCheckConstraint("CK_CustomerCashEntries_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_CustomerCashEntries_Direction", "[Direction] IN ('In','Out')");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierCashEntry", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<int>("SupplierId").HasColumnType("int");
            entity.Property<string>("Direction").IsRequired().HasMaxLength(3).HasColumnType("nvarchar(3)");
            entity.Property<DateOnly>("EntryDate").HasColumnType("date");
            entity.Property<int>("MoneyAccountId").HasColumnType("int");
            entity.Property<string>("Notes").IsRequired().HasMaxLength(300).HasColumnType("nvarchar(300)");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<string>("Reference").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            entity.Property<Guid>("RequestId").HasColumnType("uniqueidentifier");
            entity.HasKey("Id");
            entity.HasIndex("SupplierId");
            entity.HasIndex("MoneyAccountId");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("RequestId").IsUnique();
            entity.ToTable("SupplierCashEntries", table =>
            {
                table.HasCheckConstraint("CK_SupplierCashEntries_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_SupplierCashEntries_Direction", "[Direction] IN ('In','Out')");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.CustomerReceiptReversal", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<int>("CustomerReceiptId").HasColumnType("int");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200)
                .HasColumnType("nvarchar(200)");
            entity.Property<DateOnly>("ReversalDate").HasColumnType("date");
            entity.HasKey("Id");
            entity.HasIndex("CustomerReceiptId").IsUnique();
            entity.HasIndex("PostedByUserId");
            entity.ToTable("CustomerReceiptReversals");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.CustomerReceipt", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<int>("MoneyAccountId").HasColumnType("int");
            entity.Property<string>("Notes").IsRequired().HasMaxLength(300)
                .HasColumnType("nvarchar(300)");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<int>("RaBillIssueId").HasColumnType("int");
            entity.Property<int?>("VoucherId").HasColumnType("int");
            entity.Property<DateOnly>("ReceiptDate").HasColumnType("date");
            entity.Property<string>("Reference").IsRequired().HasMaxLength(100)
                .HasColumnType("nvarchar(100)");
            entity.HasKey("Id");
            entity.HasIndex("MoneyAccountId");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("RaBillIssueId");
            entity.HasIndex("Reference").IsUnique().HasFilter("[VoucherId] IS NULL");
            entity.HasIndex("VoucherId", "RaBillIssueId").IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.ToTable("CustomerReceipts", table =>
            {
                table.HasCheckConstraint("CK_CustomerReceipts_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_CustomerReceipts_Voucher", "[VoucherId] IS NULL OR [VoucherId] <> [Id]");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierPaymentReversal", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<bool>("FundsRestoredConfirmed").HasColumnType("bit");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<int>("PurchasePaymentId").HasColumnType("int");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200)
                .HasColumnType("nvarchar(200)");
            entity.Property<DateOnly>("ReversalDate").HasColumnType("date");
            entity.HasKey("Id");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("PurchasePaymentId").IsUnique();
            entity.ToTable("SupplierPaymentReversals");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierPaymentAllocation", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<DateTime>("AllocatedUtc").HasColumnType("datetime2");
            entity.Property<int>("AllocatedByUserId").HasColumnType("int");
            entity.Property<int>("MoneyAccountId").HasColumnType("int");
            entity.Property<int>("PurchasePaymentId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("AllocatedByUserId");
            entity.HasIndex("MoneyAccountId");
            entity.HasIndex("PurchasePaymentId").IsUnique();
            entity.ToTable("SupplierPaymentAllocations");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Customer", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("ContactName").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<string>("Phone").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<string>("City").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.HasIndex("Phone").IsUnique().HasFilter("[Phone] <> ''");
            entity.ToTable("Customers");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Supplier", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("ContactName").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<string>("Phone").IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            entity.Property<string>("City").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.HasIndex("Phone").IsUnique().HasFilter("[Phone] <> ''");
            entity.ToTable("Suppliers");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseInvoice", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<int>("CreatedByUserId").HasColumnType("int");
            entity.Property<DateTime>("CreatedUtc").HasColumnType("datetime2");
            entity.Property<DateTime?>("CancelledUtc").HasColumnType("datetime2");
            entity.Property<int?>("CancelledByUserId").HasColumnType("int");
            entity.Property<string>("CancellationReason").HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<DateOnly>("InvoiceDate").HasColumnType("date");
            entity.Property<string>("InvoiceNumber").IsRequired().HasMaxLength(60)
                .HasColumnType("nvarchar(60)");
            entity.Property<string>("Notes").IsRequired().HasMaxLength(500)
                .HasColumnType("nvarchar(500)");
            entity.Property<int?>("SiteId").HasColumnType("int");
            entity.Property<int?>("WarehouseId").HasColumnType("int");
            entity.Property<int>("SupplierId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("CreatedByUserId");
            entity.HasIndex("SiteId");
            entity.HasIndex("WarehouseId");
            entity.HasIndex("SupplierId", "InvoiceNumber").IsUnique().HasFilter("[CancelledUtc] IS NULL");
            entity.HasIndex("CancelledByUserId");
            entity.ToTable("PurchaseInvoices", table =>
            {
                table.HasCheckConstraint("CK_PurchaseInvoices_Location", "([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL)");
                table.HasCheckConstraint("CK_PurchaseInvoices_Cancellation", "[CancelledUtc] IS NULL AND [CancelledByUserId] IS NULL AND [CancellationReason] IS NULL OR [CancelledUtc] IS NOT NULL AND [CancelledByUserId] IS NOT NULL AND [CancellationReason] IS NOT NULL");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchasePayment", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<string>("Method").IsRequired().HasMaxLength(20)
                .HasColumnType("nvarchar(20)");
            entity.Property<string>("Notes").IsRequired().HasMaxLength(300)
                .HasColumnType("nvarchar(300)");
            entity.Property<DateOnly>("PaymentDate").HasColumnType("date");
            entity.Property<int>("PurchaseInvoiceId").HasColumnType("int");
            entity.Property<int?>("VoucherId").HasColumnType("int");
            entity.Property<string>("Reference").IsRequired().HasMaxLength(100)
                .HasColumnType("nvarchar(100)");
            entity.Property<int>("RecordedByUserId").HasColumnType("int");
            entity.Property<DateTime>("RecordedUtc").HasColumnType("datetime2");
            entity.HasKey("Id");
            entity.HasIndex("PurchaseInvoiceId", "Reference").IsUnique();
            entity.HasIndex("VoucherId", "PurchaseInvoiceId").IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.HasIndex("RecordedByUserId");
            entity.ToTable("PurchasePayments", table =>
            {
                table.HasCheckConstraint("CK_PurchasePayments_Amount", "CAST([Amount] AS decimal(18,2)) > 0");
                table.HasCheckConstraint("CK_PurchasePayments_Voucher", "[VoucherId] IS NULL OR [VoucherId] <> [Id]");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseReturn", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<int>("PurchaseInvoiceLineId").HasColumnType("int");
            entity.Property<int?>("VoucherId").HasColumnType("int");
            entity.Property<Guid?>("RequestId").HasColumnType("uniqueidentifier");
            entity.Property<decimal>("Quantity").HasPrecision(18, 3)
                .HasColumnType("decimal(18,3)");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200)
                .HasColumnType("nvarchar(200)");
            entity.HasKey("Id");
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("PurchaseInvoiceLineId", "Id");
            entity.HasIndex("VoucherId", "PurchaseInvoiceLineId").IsUnique().HasFilter("[VoucherId] IS NOT NULL");
            entity.HasIndex("RequestId").IsUnique().HasFilter("[RequestId] IS NOT NULL");
            entity.ToTable("PurchaseReturns", table =>
            {
                table.HasCheckConstraint("CK_PurchaseReturns_Voucher", "[VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL)");
                table.HasCheckConstraint("CK_PurchaseReturns_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0");
                table.HasCheckConstraint("CK_PurchaseReturns_Amount",
                    "CAST([Amount] AS decimal(18,2)) >= 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseReceipt", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<int>("PurchaseInvoiceId").HasColumnType("int");
            entity.Property<int>("ReceivedByUserId").HasColumnType("int");
            entity.Property<DateTime>("ReceivedUtc").HasColumnType("datetime2");
            entity.HasKey("Id");
            entity.HasIndex("PurchaseInvoiceId").IsUnique();
            entity.HasIndex("ReceivedByUserId");
            entity.ToTable("PurchaseReceipts");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseInvoiceLine", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<int>("MaterialId").HasColumnType("int");
            entity.Property<int>("PurchaseInvoiceId").HasColumnType("int");
            entity.Property<decimal>("Quantity").HasPrecision(18, 3)
                .HasColumnType("decimal(18,3)");
            entity.Property<string>("Unit").IsRequired().HasMaxLength(30)
                .HasColumnType("nvarchar(30)");
            entity.Property<decimal>("UnitPrice").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.HasKey("Id");
            entity.HasIndex("MaterialId");
            entity.HasIndex("PurchaseInvoiceId", "MaterialId").IsUnique();
            entity.ToTable("PurchaseInvoiceLines", table =>
            {
                table.HasCheckConstraint("CK_PurchaseLines_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0 AND " +
                    "CAST([Quantity] AS decimal(18,3)) <= 1000000");
                table.HasCheckConstraint("CK_PurchaseLines_Price",
                    "CAST([UnitPrice] AS decimal(18,2)) >= 0 AND " +
                    "CAST([UnitPrice] AS decimal(18,2)) <= 1000000");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBill", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("BillNumber").IsRequired().HasMaxLength(50)
                .HasColumnType("nvarchar(50)");
            entity.Property<DateOnly>("BillDate").HasColumnType("date");
            entity.Property<int>("CreatedByUserId").HasColumnType("int");
            entity.Property<DateTime>("CreatedUtc").HasColumnType("datetime2");
            entity.Property<string>("Notes").IsRequired().HasMaxLength(500)
                .HasColumnType("nvarchar(500)");
            entity.Property<DateOnly>("PeriodEnd").HasColumnType("date");
            entity.Property<DateOnly>("PeriodStart").HasColumnType("date");
            entity.Property<int>("ProjectId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("CreatedByUserId");
            entity.HasIndex("ProjectId", "BillNumber").IsUnique();
            entity.ToTable("RaBills");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBillIssue", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<int>("CustomerId").HasColumnType("int");
            entity.Property<string>("CustomerName").IsRequired().HasMaxLength(150)
                .HasColumnType("nvarchar(150)");
            entity.Property<int>("IssuedByUserId").HasColumnType("int");
            entity.Property<DateTime>("IssuedUtc").HasColumnType("datetime2");
            entity.Property<int>("RaBillId").HasColumnType("int");
            entity.HasKey("Id");
            entity.HasIndex("CustomerId");
            entity.HasIndex("IssuedByUserId");
            entity.HasIndex("RaBillId").IsUnique();
            entity.ToTable("RaBillIssues", table =>
                table.HasCheckConstraint("CK_RaBillIssues_Amount", "[Amount] > 0"));
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBillLine", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("Description").IsRequired().HasMaxLength(200)
                .HasColumnType("nvarchar(200)");
            entity.Property<decimal>("Quantity").HasPrecision(18, 3)
                .HasColumnType("decimal(18,3)");
            entity.Property<int>("RaBillId").HasColumnType("int");
            entity.Property<decimal>("Rate").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<string>("Unit").IsRequired().HasMaxLength(30)
                .HasColumnType("nvarchar(30)");
            entity.HasKey("Id");
            entity.HasIndex("RaBillId");
            entity.ToTable("RaBillLines", table =>
            {
                table.HasCheckConstraint("CK_RaBillLines_Quantity",
                    "CAST([Quantity] AS decimal(18,3)) > 0");
                table.HasCheckConstraint("CK_RaBillLines_Rate",
                    "CAST([Rate] AS decimal(18,2)) >= 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SalesCreditNote", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<decimal>("Amount").HasPrecision(18, 2)
                .HasColumnType("decimal(18,2)");
            entity.Property<DateOnly>("CreditDate").HasColumnType("date");
            entity.Property<string>("CreditNumber").IsRequired().HasMaxLength(50)
                .HasColumnType("nvarchar(50)");
            entity.Property<int>("PostedByUserId").HasColumnType("int");
            entity.Property<DateTime>("PostedUtc").HasColumnType("datetime2");
            entity.Property<int>("RaBillIssueId").HasColumnType("int");
            entity.Property<string>("Reason").IsRequired().HasMaxLength(200)
                .HasColumnType("nvarchar(200)");
            entity.HasKey("Id");
            entity.HasIndex("CreditNumber").IsUnique();
            entity.HasIndex("PostedByUserId");
            entity.HasIndex("RaBillIssueId");
            entity.ToTable("SalesCreditNotes", table =>
                table.HasCheckConstraint("CK_SalesCreditNotes_Amount", "[Amount] > 0"));
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Warehouse", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int").UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("Location").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<string>("SupervisorName").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.ToTable("Warehouses");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Site", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<int>("ProjectId").HasColumnType("int");
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("Location").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<string>("SupervisorName").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<string>("WorkStage").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("ProjectId", "Code").IsUnique();
            entity.ToTable("Sites");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.BankStatementEntry", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "Account")
                .WithMany().HasForeignKey("BankAccountId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("CreatedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("MatchedByUserId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Account");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.ProjectFinancialEvent", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.Project", null).WithMany()
                .HasForeignKey("ProjectId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null).WithMany()
                .HasForeignKey("PerformedByUserId").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.BankStatementMatchAudit", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.BankStatementEntry", "Entry")
                .WithMany().HasForeignKey("BankStatementEntryId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PerformedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Entry");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.BankStatementClosing", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "Account")
                .WithMany().HasForeignKey("BankAccountId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("RecordedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Account");
        });


        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxAdjustment", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.InvoiceTaxPosting", "Posting")
                .WithMany().HasForeignKey("InvoiceTaxPostingId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Posting");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxAdjustmentLine", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.InvoiceTaxAdjustment", "Adjustment")
                .WithMany("Lines").HasForeignKey("InvoiceTaxAdjustmentId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Adjustment");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierTdsWithholding", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.InvoiceTaxPosting", "TaxPosting")
                .WithMany().HasForeignKey("InvoiceTaxPostingId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchaseInvoice", "Invoice")
                .WithOne("Withholding").HasForeignKey("SRConstruction.Api.Entities.SupplierTdsWithholding", "PurchaseInvoiceId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Invoice");
            entity.Navigation("TaxPosting");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxPosting", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.InvoiceTaxLine", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.InvoiceTaxPosting", "Posting")
                .WithMany("Lines").HasForeignKey("InvoiceTaxPostingId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Posting");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.CustomerCashEntry", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "Account").WithMany()
                .HasForeignKey("MoneyAccountId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Customer", "Customer").WithMany()
                .HasForeignKey("CustomerId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Project", "Project").WithMany()
                .HasForeignKey("ProjectId").OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null).WithMany()
                .HasForeignKey("PostedByUserId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Account");
            entity.Navigation("Customer");
            entity.Navigation("Project");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierCashEntry", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "Account").WithMany()
                .HasForeignKey("MoneyAccountId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Supplier", "Supplier").WithMany()
                .HasForeignKey("SupplierId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null).WithMany()
                .HasForeignKey("PostedByUserId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Account");
            entity.Navigation("Supplier");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.CustomerReceiptReversal", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.CustomerReceipt", "Receipt")
                .WithOne("Reversal")
                .HasForeignKey("SRConstruction.Api.Entities.CustomerReceiptReversal", "CustomerReceiptId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Receipt");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.CustomerReceipt", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "Account")
                .WithMany().HasForeignKey("MoneyAccountId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.RaBillIssue", "Issue")
                .WithMany("Receipts").HasForeignKey("RaBillIssueId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.CustomerReceipt", null)
                .WithMany().HasForeignKey("VoucherId").OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Account");
            entity.Navigation("Issue");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierPaymentReversal", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchasePayment", "Payment")
                .WithOne("Reversal")
                .HasForeignKey("SRConstruction.Api.Entities.SupplierPaymentReversal", "PurchasePaymentId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Payment");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SupplierPaymentAllocation", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("AllocatedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "Account")
                .WithMany().HasForeignKey("MoneyAccountId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchasePayment", "Payment")
                .WithOne("Allocation")
                .HasForeignKey("SRConstruction.Api.Entities.SupplierPaymentAllocation", "PurchasePaymentId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Account");
            entity.Navigation("Payment");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialClassification", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MaterialClassification", null)
                .WithMany().HasForeignKey("ParentId").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Material", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MaterialClassification", null)
                .WithMany().HasForeignKey("ClassificationId").OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.MaterialUnit", null)
                .WithMany().HasForeignKey("UnitId").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MoneyAccount", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("CreatedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MoneyTransfer", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "FromAccount")
                .WithMany().HasForeignKey("FromAccountId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.MoneyAccount", "ToAccount")
                .WithMany().HasForeignKey("ToAccountId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("FromAccount");
            entity.Navigation("ToAccount");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.OpeningStockEntry", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Material", "Material")
                .WithMany().HasForeignKey("MaterialId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Site", "Site")
                .WithMany().HasForeignKey("SiteId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.Warehouse", "Warehouse")
                .WithMany().HasForeignKey("WarehouseId").OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.OpeningStockEntry", null)
                .WithMany().HasForeignKey("VoucherId").OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Warehouse");
            entity.Navigation("Material");
            entity.Navigation("Site");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseInvoice", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("CancelledByUserId").OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("CreatedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Site", "Site")
                .WithMany().HasForeignKey("SiteId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.Warehouse", "Warehouse")
                .WithMany().HasForeignKey("WarehouseId").OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Warehouse");
            entity.HasOne("SRConstruction.Api.Entities.Supplier", "Supplier")
                .WithMany().HasForeignKey("SupplierId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Site");
            entity.Navigation("Supplier");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchasePayment", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("RecordedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchaseInvoice", "Invoice")
                .WithMany("Payments").HasForeignKey("PurchaseInvoiceId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchasePayment", null)
                .WithMany().HasForeignKey("VoucherId").OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Invoice");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseReturn", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchaseInvoiceLine", "Line")
                .WithMany("Returns").HasForeignKey("PurchaseInvoiceLineId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchaseReturn", null)
                .WithMany().HasForeignKey("VoucherId").OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Line");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseReceipt", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("ReceivedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchaseInvoice", "Invoice")
                .WithOne("Receipt").HasForeignKey("SRConstruction.Api.Entities.PurchaseReceipt", "PurchaseInvoiceId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Invoice");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseInvoiceLine", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.Material", "Material")
                .WithMany().HasForeignKey("MaterialId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.PurchaseInvoice", "PurchaseInvoice")
                .WithMany("Lines").HasForeignKey("PurchaseInvoiceId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
            entity.Navigation("Material");
            entity.Navigation("PurchaseInvoice");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBill", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("CreatedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Project", "Project")
                .WithMany().HasForeignKey("ProjectId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Project");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBillIssue", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("IssuedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Customer", "Customer")
                .WithMany().HasForeignKey("CustomerId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.RaBill", "RaBill")
                .WithOne("Issue")
                .HasForeignKey("SRConstruction.Api.Entities.RaBillIssue", "RaBillId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Customer");
            entity.Navigation("RaBill");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBillLine", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.RaBill", "RaBill")
                .WithMany("Lines").HasForeignKey("RaBillId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
            entity.Navigation("RaBill");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.SalesCreditNote", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.RaBillIssue", "Issue")
                .WithMany("CreditNotes").HasForeignKey("RaBillIssueId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Issue");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialTransfer", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.Site", "FromSite")
                .WithMany().HasForeignKey("FromSiteId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.Warehouse", "FromWarehouse")
                .WithMany().HasForeignKey("FromWarehouseId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.Site", "ToSite")
                .WithMany().HasForeignKey("ToSiteId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.Warehouse", "ToWarehouse")
                .WithMany().HasForeignKey("ToWarehouseId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.Material", "Material")
                .WithMany().HasForeignKey("MaterialId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("DispatchedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.MaterialTransferVoucher", "Voucher")
                .WithMany().HasForeignKey("VoucherId").OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Voucher");
            entity.Navigation("FromSite");
            entity.Navigation("FromWarehouse");
            entity.Navigation("ToSite");
            entity.Navigation("ToWarehouse");
            entity.Navigation("Material");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialTransferEvent", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.MaterialTransfer", "Transfer")
                .WithMany("Events").HasForeignKey("TransferId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Transfer");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.StockMovement", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("PostedByUserId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Material", "Material")
                .WithMany().HasForeignKey("MaterialId")
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne("SRConstruction.Api.Entities.Site", "Site")
                .WithMany().HasForeignKey("SiteId")
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.StockMovement", null)
                .WithMany().HasForeignKey("IssueVoucherId").OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.StockMovement", null)
                .WithMany().HasForeignKey("AdjustmentVoucherId").OnDelete(DeleteBehavior.Restrict);
            entity.HasOne("SRConstruction.Api.Entities.Warehouse", "Warehouse")
                .WithMany().HasForeignKey("WarehouseId").OnDelete(DeleteBehavior.Restrict);
            entity.Navigation("Warehouse");
            entity.Navigation("Material");
            entity.Navigation("Site");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.MaterialTransfer", entity =>
        {
            entity.Navigation("Events");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.CustomerReceipt", entity =>
        {
            entity.Navigation("Reversal");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchasePayment", entity =>
        {
            entity.Navigation("Allocation");
            entity.Navigation("Reversal");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBillIssue", entity =>
        {
            entity.Navigation("CreditNotes");
            entity.Navigation("Receipts");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.RaBill", entity =>
        {
            entity.Navigation("Issue");
            entity.Navigation("Lines");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseInvoiceLine", entity =>
        {
            entity.Navigation("Returns");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.PurchaseInvoice", entity =>
        {
            entity.Navigation("Receipt");
            entity.Navigation("Lines");
            entity.Navigation("Payments");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Site", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.Project", "Project")
                .WithMany("Sites")
                .HasForeignKey("ProjectId")
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
            entity.Navigation("Project");
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Project", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.Customer", "Customer").WithMany().HasForeignKey("CustomerId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.Navigation("Customer");
            entity.Navigation("Sites");
        });

        modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserClaim<int>", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserLogin<int>", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

        modelBuilder.Entity("Microsoft.AspNetCore.Identity.IdentityUserToken<int>", entity =>
        {
            entity.HasOne("SRConstruction.Api.Entities.AppUser", null)
                .WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade).IsRequired();
        });

    }
}

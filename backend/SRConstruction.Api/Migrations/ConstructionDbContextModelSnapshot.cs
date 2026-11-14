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

        modelBuilder.Entity("SRConstruction.Api.Entities.Material", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("Category").IsRequired().HasMaxLength(80).HasColumnType("nvarchar(80)");
            entity.Property<string>("Unit").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<decimal>("StandardRate").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("ReorderLevel").HasPrecision(18, 3).HasColumnType("decimal(18,3)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.ToTable("Materials", table =>
            {
                table.HasCheckConstraint("CK_Materials_StandardRate", "[StandardRate] >= 0");
                table.HasCheckConstraint("CK_Materials_ReorderLevel", "[ReorderLevel] >= 0");
            });
        });

        modelBuilder.Entity("SRConstruction.Api.Entities.Project", entity =>
        {
            entity.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int")
                .UseIdentityColumn();
            entity.Property<string>("Code").IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("ClientName").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            entity.Property<string>("Location").IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            entity.Property<string>("ManagerName").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            entity.Property<decimal>("ContractValue").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
            entity.Property<decimal>("ProgressPercentage").HasPrecision(5, 2).HasColumnType("decimal(5,2)");
            entity.Property<bool>("IsActive").ValueGeneratedOnAdd().HasColumnType("bit").HasDefaultValue(true);
            entity.HasKey("Id");
            entity.HasIndex("Code").IsUnique();
            entity.ToTable("Projects", table =>
            {
                table.HasCheckConstraint("CK_Projects_ContractValue", "[ContractValue] >= 0");
                table.HasCheckConstraint("CK_Projects_Progress", "[ProgressPercentage] >= 0 AND [ProgressPercentage] <= 100");
            });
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
            entity.Navigation("Sites");
        });
    }
}

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000100_InitialMasters'
)
BEGIN
    CREATE TABLE [Materials] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Category] nvarchar(80) NOT NULL,
        [Unit] nvarchar(30) NOT NULL,
        [StandardRate] decimal(18,2) NOT NULL,
        [ReorderLevel] decimal(18,3) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Materials] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Materials_StandardRate] CHECK ([StandardRate] >= 0),
        CONSTRAINT [CK_Materials_ReorderLevel] CHECK ([ReorderLevel] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000100_InitialMasters'
)
BEGIN
    CREATE TABLE [Projects] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ClientName] nvarchar(150) NOT NULL,
        [Location] nvarchar(200) NOT NULL,
        [ManagerName] nvarchar(120) NOT NULL,
        [ContractValue] decimal(18,2) NOT NULL,
        [ProgressPercentage] decimal(5,2) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Projects] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Projects_ContractValue] CHECK ([ContractValue] >= 0),
        CONSTRAINT [CK_Projects_Progress] CHECK ([ProgressPercentage] >= 0 AND [ProgressPercentage] <= 100)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000100_InitialMasters'
)
BEGIN
    CREATE TABLE [Sites] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Location] nvarchar(200) NOT NULL,
        [SupervisorName] nvarchar(120) NOT NULL,
        [WorkStage] nvarchar(120) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Sites] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Sites_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [Projects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000100_InitialMasters'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Materials_Code] ON [Materials] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000100_InitialMasters'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Projects_Code] ON [Projects] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000100_InitialMasters'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Sites_ProjectId_Code] ON [Sites] ([ProjectId], [Code]) WHERE [ProjectId] IS NOT NULL AND [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000100_InitialMasters'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000100_InitialMasters', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] int NOT NULL IDENTITY,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        [FullName] nvarchar(120) NOT NULL,
        [Role] nvarchar(30) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AspNetUsers_Role] CHECK ([Role] IN ('Admin','ProjectManager','StoreKeeper','Accountant','Viewer'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(128) NOT NULL,
        [ProviderKey] nvarchar(128) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] int NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] int NOT NULL,
        [LoginProvider] nvarchar(128) NOT NULL,
        [Name] nvarchar(128) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000200_AddStaffAuthentication'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000200_AddStaffAuthentication', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000300_AddSupplierMaster'
)
BEGIN
    CREATE TABLE [Suppliers] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ContactName] nvarchar(120) NOT NULL,
        [Phone] nvarchar(20) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000300_AddSupplierMaster'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Suppliers_Code] ON [Suppliers] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000300_AddSupplierMaster'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000300_AddSupplierMaster', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000400_AddOpeningStock'
)
BEGIN
    CREATE TABLE [OpeningStockEntries] (
        [Id] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [MaterialId] int NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        [UnitCost] decimal(18,2) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_OpeningStockEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_OpeningStock_Quantity] CHECK (CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Quantity] AS decimal(18,3)) <= 1000000),
        CONSTRAINT [CK_OpeningStock_UnitCost] CHECK (CAST([UnitCost] AS decimal(18,2)) >= 0 AND CAST([UnitCost] AS decimal(18,2)) <= 1000000),
        CONSTRAINT [FK_OpeningStockEntries_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OpeningStockEntries_Materials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [Materials] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OpeningStockEntries_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000400_AddOpeningStock'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OpeningStockEntries_SiteId_MaterialId] ON [OpeningStockEntries] ([SiteId], [MaterialId]) WHERE [SiteId] IS NOT NULL AND [MaterialId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000400_AddOpeningStock'
)
BEGIN
    CREATE INDEX [IX_OpeningStockEntries_MaterialId] ON [OpeningStockEntries] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000400_AddOpeningStock'
)
BEGIN
    CREATE INDEX [IX_OpeningStockEntries_PostedByUserId] ON [OpeningStockEntries] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000400_AddOpeningStock'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000400_AddOpeningStock', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000500_AddStockMovements'
)
BEGIN
    CREATE TABLE [StockMovements] (
        [Id] int NOT NULL IDENTITY,
        [SiteId] int NOT NULL,
        [MaterialId] int NOT NULL,
        [Kind] int NOT NULL,
        [BookQuantity] decimal(18,3) NOT NULL,
        [QuantityChange] decimal(18,3) NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [WorkFront] nvarchar(150) NOT NULL,
        [IssuedTo] nvarchar(120) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_StockMovements] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StockMovements_Kind] CHECK ([Kind] IN (1,2)),
        CONSTRAINT [CK_StockMovements_Change] CHECK (CAST([QuantityChange] AS decimal(18,3)) <> 0 AND ([Kind] = 1 OR CAST([QuantityChange] AS decimal(18,3)) < 0)),
        CONSTRAINT [FK_StockMovements_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StockMovements_Materials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [Materials] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StockMovements_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000500_AddStockMovements'
)
BEGIN
    CREATE INDEX [IX_StockMovements_SiteId_MaterialId_Id] ON [StockMovements] ([SiteId], [MaterialId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000500_AddStockMovements'
)
BEGIN
    CREATE INDEX [IX_StockMovements_Kind_Id] ON [StockMovements] ([Kind], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000500_AddStockMovements'
)
BEGIN
    CREATE INDEX [IX_StockMovements_MaterialId] ON [StockMovements] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000500_AddStockMovements'
)
BEGIN
    CREATE INDEX [IX_StockMovements_PostedByUserId] ON [StockMovements] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000500_AddStockMovements'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000500_AddStockMovements', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    CREATE TABLE [PurchaseInvoices] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [SiteId] int NOT NULL,
        [InvoiceNumber] nvarchar(60) NOT NULL,
        [InvoiceDate] date NOT NULL,
        [Notes] nvarchar(500) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [CreatedByUserId] int NOT NULL,
        CONSTRAINT [PK_PurchaseInvoices] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PurchaseInvoices_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PurchaseInvoices_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PurchaseInvoices_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    CREATE TABLE [PurchaseInvoiceLines] (
        [Id] int NOT NULL IDENTITY,
        [PurchaseInvoiceId] int NOT NULL,
        [MaterialId] int NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        [Unit] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_PurchaseInvoiceLines] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PurchaseLines_Quantity] CHECK (CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Quantity] AS decimal(18,3)) <= 1000000),
        CONSTRAINT [CK_PurchaseLines_Price] CHECK (CAST([UnitPrice] AS decimal(18,2)) >= 0 AND CAST([UnitPrice] AS decimal(18,2)) <= 1000000),
        CONSTRAINT [FK_PurchaseInvoiceLines_PurchaseInvoices_PurchaseInvoiceId] FOREIGN KEY ([PurchaseInvoiceId]) REFERENCES [PurchaseInvoices] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_PurchaseInvoiceLines_Materials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [Materials] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchaseInvoices_SupplierId_InvoiceNumber] ON [PurchaseInvoices] ([SupplierId], [InvoiceNumber]) WHERE [SupplierId] IS NOT NULL AND [InvoiceNumber] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    CREATE INDEX [IX_PurchaseInvoices_SiteId] ON [PurchaseInvoices] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    CREATE INDEX [IX_PurchaseInvoices_CreatedByUserId] ON [PurchaseInvoices] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchaseInvoiceLines_PurchaseInvoiceId_MaterialId] ON [PurchaseInvoiceLines] ([PurchaseInvoiceId], [MaterialId]) WHERE [PurchaseInvoiceId] IS NOT NULL AND [MaterialId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    CREATE INDEX [IX_PurchaseInvoiceLines_MaterialId] ON [PurchaseInvoiceLines] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000600_AddPurchaseInvoiceDrafts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000600_AddPurchaseInvoiceDrafts', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000700_AddPurchaseReceipts'
)
BEGIN
    CREATE TABLE [PurchaseReceipts] (
        [Id] int NOT NULL IDENTITY,
        [PurchaseInvoiceId] int NOT NULL,
        [ReceivedUtc] datetime2 NOT NULL,
        [ReceivedByUserId] int NOT NULL,
        CONSTRAINT [PK_PurchaseReceipts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PurchaseReceipts_PurchaseInvoices_PurchaseInvoiceId] FOREIGN KEY ([PurchaseInvoiceId]) REFERENCES [PurchaseInvoices] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PurchaseReceipts_AspNetUsers_ReceivedByUserId] FOREIGN KEY ([ReceivedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000700_AddPurchaseReceipts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchaseReceipts_PurchaseInvoiceId] ON [PurchaseReceipts] ([PurchaseInvoiceId]) WHERE [PurchaseInvoiceId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000700_AddPurchaseReceipts'
)
BEGIN
    CREATE INDEX [IX_PurchaseReceipts_ReceivedByUserId] ON [PurchaseReceipts] ([ReceivedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000700_AddPurchaseReceipts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000700_AddPurchaseReceipts', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000800_AddPurchasePayments'
)
BEGIN
    CREATE TABLE [PurchasePayments] (
        [Id] int NOT NULL IDENTITY,
        [PurchaseInvoiceId] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [PaymentDate] date NOT NULL,
        [Method] nvarchar(20) NOT NULL,
        [Reference] nvarchar(100) NOT NULL,
        [Notes] nvarchar(300) NOT NULL,
        [RecordedUtc] datetime2 NOT NULL,
        [RecordedByUserId] int NOT NULL,
        CONSTRAINT [PK_PurchasePayments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PurchasePayments_Amount] CHECK (CAST([Amount] AS decimal(18,2)) > 0),
        CONSTRAINT [FK_PurchasePayments_PurchaseInvoices_PurchaseInvoiceId] FOREIGN KEY ([PurchaseInvoiceId]) REFERENCES [PurchaseInvoices] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PurchasePayments_AspNetUsers_RecordedByUserId] FOREIGN KEY ([RecordedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000800_AddPurchasePayments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchasePayments_PurchaseInvoiceId_Reference] ON [PurchasePayments] ([PurchaseInvoiceId], [Reference]) WHERE [PurchaseInvoiceId] IS NOT NULL AND [Reference] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000800_AddPurchasePayments'
)
BEGIN
    CREATE INDEX [IX_PurchasePayments_RecordedByUserId] ON [PurchasePayments] ([RecordedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000800_AddPurchasePayments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000800_AddPurchasePayments', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000900_AddPurchaseReturns'
)
BEGIN
    CREATE TABLE [PurchaseReturns] (
        [Id] int NOT NULL IDENTITY,
        [PurchaseInvoiceLineId] int NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_PurchaseReturns] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PurchaseReturns_Quantity] CHECK (CAST([Quantity] AS decimal(18,3)) > 0),
        CONSTRAINT [CK_PurchaseReturns_Amount] CHECK (CAST([Amount] AS decimal(18,2)) >= 0),
        CONSTRAINT [FK_PurchaseReturns_PurchaseInvoiceLines_PurchaseInvoiceLineId] FOREIGN KEY ([PurchaseInvoiceLineId]) REFERENCES [PurchaseInvoiceLines] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PurchaseReturns_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000900_AddPurchaseReturns'
)
BEGIN
    CREATE INDEX [IX_PurchaseReturns_PurchaseInvoiceLineId_Id] ON [PurchaseReturns] ([PurchaseInvoiceLineId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000900_AddPurchaseReturns'
)
BEGIN
    CREATE INDEX [IX_PurchaseReturns_PostedByUserId] ON [PurchaseReturns] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114000900_AddPurchaseReturns'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114000900_AddPurchaseReturns', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001000_AddRaBillDrafts'
)
BEGIN
    CREATE TABLE [RaBills] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [BillNumber] nvarchar(50) NOT NULL,
        [BillDate] date NOT NULL,
        [PeriodStart] date NOT NULL,
        [PeriodEnd] date NOT NULL,
        [Notes] nvarchar(500) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [CreatedByUserId] int NOT NULL,
        CONSTRAINT [PK_RaBills] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RaBills_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [Projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RaBills_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001000_AddRaBillDrafts'
)
BEGIN
    CREATE TABLE [RaBillLines] (
        [Id] int NOT NULL IDENTITY,
        [RaBillId] int NOT NULL,
        [Description] nvarchar(200) NOT NULL,
        [Unit] nvarchar(30) NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        [Rate] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_RaBillLines] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_RaBillLines_Quantity] CHECK (CAST([Quantity] AS decimal(18,3)) > 0),
        CONSTRAINT [CK_RaBillLines_Rate] CHECK (CAST([Rate] AS decimal(18,2)) >= 0),
        CONSTRAINT [FK_RaBillLines_RaBills_RaBillId] FOREIGN KEY ([RaBillId]) REFERENCES [RaBills] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001000_AddRaBillDrafts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_RaBills_ProjectId_BillNumber] ON [RaBills] ([ProjectId], [BillNumber]) WHERE [ProjectId] IS NOT NULL AND [BillNumber] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001000_AddRaBillDrafts'
)
BEGIN
    CREATE INDEX [IX_RaBills_CreatedByUserId] ON [RaBills] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001000_AddRaBillDrafts'
)
BEGIN
    CREATE INDEX [IX_RaBillLines_RaBillId] ON [RaBillLines] ([RaBillId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001000_AddRaBillDrafts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114001000_AddRaBillDrafts', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001100_AddCustomerMaster'
)
BEGIN
    CREATE TABLE [Customers] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [ContactName] nvarchar(120) NOT NULL,
        [Phone] nvarchar(20) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001100_AddCustomerMaster'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Customers_Code] ON [Customers] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001100_AddCustomerMaster'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114001100_AddCustomerMaster', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001200_AddRaBillIssues'
)
BEGIN
    CREATE TABLE [RaBillIssues] (
        [Id] int NOT NULL IDENTITY,
        [RaBillId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [CustomerName] nvarchar(150) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [IssuedUtc] datetime2 NOT NULL,
        [IssuedByUserId] int NOT NULL,
        CONSTRAINT [PK_RaBillIssues] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_RaBillIssues_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_RaBillIssues_RaBills_RaBillId] FOREIGN KEY ([RaBillId]) REFERENCES [RaBills] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RaBillIssues_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RaBillIssues_AspNetUsers_IssuedByUserId] FOREIGN KEY ([IssuedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001200_AddRaBillIssues'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_RaBillIssues_RaBillId] ON [RaBillIssues] ([RaBillId]) WHERE [RaBillId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001200_AddRaBillIssues'
)
BEGIN
    CREATE INDEX [IX_RaBillIssues_CustomerId] ON [RaBillIssues] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001200_AddRaBillIssues'
)
BEGIN
    CREATE INDEX [IX_RaBillIssues_IssuedByUserId] ON [RaBillIssues] ([IssuedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001200_AddRaBillIssues'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114001200_AddRaBillIssues', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001300_AddSalesCreditNotes'
)
BEGIN
    CREATE TABLE [SalesCreditNotes] (
        [Id] int NOT NULL IDENTITY,
        [RaBillIssueId] int NOT NULL,
        [CreditNumber] nvarchar(50) NOT NULL,
        [CreditDate] date NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_SalesCreditNotes] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SalesCreditNotes_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_SalesCreditNotes_RaBillIssues_RaBillIssueId] FOREIGN KEY ([RaBillIssueId]) REFERENCES [RaBillIssues] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SalesCreditNotes_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001300_AddSalesCreditNotes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SalesCreditNotes_CreditNumber] ON [SalesCreditNotes] ([CreditNumber]) WHERE [CreditNumber] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001300_AddSalesCreditNotes'
)
BEGIN
    CREATE INDEX [IX_SalesCreditNotes_RaBillIssueId] ON [SalesCreditNotes] ([RaBillIssueId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001300_AddSalesCreditNotes'
)
BEGIN
    CREATE INDEX [IX_SalesCreditNotes_PostedByUserId] ON [SalesCreditNotes] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001300_AddSalesCreditNotes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114001300_AddSalesCreditNotes', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    CREATE TABLE [MoneyAccounts] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Type] int NOT NULL,
        [BankName] nvarchar(120) NOT NULL,
        [AccountLast4] nvarchar(4) NOT NULL,
        [OpeningDate] date NOT NULL,
        [OpeningBalance] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedUtc] datetime2 NOT NULL,
        [CreatedByUserId] int NOT NULL,
        CONSTRAINT [PK_MoneyAccounts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MoneyAccounts_Type] CHECK ([Type] IN (1,2)),
        CONSTRAINT [CK_MoneyAccounts_OpeningBalance] CHECK ([OpeningBalance] >= 0),
        CONSTRAINT [FK_MoneyAccounts_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    CREATE TABLE [MoneyTransfers] (
        [Id] int NOT NULL IDENTITY,
        [FromAccountId] int NOT NULL,
        [ToAccountId] int NOT NULL,
        [Reference] nvarchar(80) NOT NULL,
        [TransferDate] date NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Notes] nvarchar(300) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_MoneyTransfers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MoneyTransfers_DifferentAccounts] CHECK ([FromAccountId] <> [ToAccountId]),
        CONSTRAINT [CK_MoneyTransfers_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_MoneyTransfers_MoneyAccounts_FromAccountId] FOREIGN KEY ([FromAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MoneyTransfers_MoneyAccounts_ToAccountId] FOREIGN KEY ([ToAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MoneyTransfers_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MoneyAccounts_Code] ON [MoneyAccounts] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    CREATE INDEX [IX_MoneyAccounts_CreatedByUserId] ON [MoneyAccounts] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MoneyTransfers_Reference] ON [MoneyTransfers] ([Reference]) WHERE [Reference] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    CREATE INDEX [IX_MoneyTransfers_FromAccountId] ON [MoneyTransfers] ([FromAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    CREATE INDEX [IX_MoneyTransfers_ToAccountId] ON [MoneyTransfers] ([ToAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    CREATE INDEX [IX_MoneyTransfers_PostedByUserId] ON [MoneyTransfers] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001400_AddMoneyAccounts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114001400_AddMoneyAccounts', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    CREATE TABLE [CustomerReceipts] (
        [Id] int NOT NULL IDENTITY,
        [RaBillIssueId] int NOT NULL,
        [MoneyAccountId] int NOT NULL,
        [Reference] nvarchar(100) NOT NULL,
        [ReceiptDate] date NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Notes] nvarchar(300) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_CustomerReceipts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CustomerReceipts_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_CustomerReceipts_RaBillIssues_RaBillIssueId] FOREIGN KEY ([RaBillIssueId]) REFERENCES [RaBillIssues] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerReceipts_MoneyAccounts_MoneyAccountId] FOREIGN KEY ([MoneyAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerReceipts_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    CREATE TABLE [SupplierPaymentAllocations] (
        [Id] int NOT NULL IDENTITY,
        [PurchasePaymentId] int NOT NULL,
        [MoneyAccountId] int NOT NULL,
        [AllocatedUtc] datetime2 NOT NULL,
        [AllocatedByUserId] int NOT NULL,
        CONSTRAINT [PK_SupplierPaymentAllocations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierPaymentAllocations_PurchasePayments_PurchasePaymentId] FOREIGN KEY ([PurchasePaymentId]) REFERENCES [PurchasePayments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierPaymentAllocations_MoneyAccounts_MoneyAccountId] FOREIGN KEY ([MoneyAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierPaymentAllocations_AspNetUsers_AllocatedByUserId] FOREIGN KEY ([AllocatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    CREATE INDEX [IX_CustomerReceipts_RaBillIssueId] ON [CustomerReceipts] ([RaBillIssueId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    CREATE INDEX [IX_CustomerReceipts_MoneyAccountId] ON [CustomerReceipts] ([MoneyAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    CREATE INDEX [IX_CustomerReceipts_PostedByUserId] ON [CustomerReceipts] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerReceipts_Reference] ON [CustomerReceipts] ([Reference]) WHERE [Reference] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SupplierPaymentAllocations_PurchasePaymentId] ON [SupplierPaymentAllocations] ([PurchasePaymentId]) WHERE [PurchasePaymentId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    CREATE INDEX [IX_SupplierPaymentAllocations_MoneyAccountId] ON [SupplierPaymentAllocations] ([MoneyAccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    CREATE INDEX [IX_SupplierPaymentAllocations_AllocatedByUserId] ON [SupplierPaymentAllocations] ([AllocatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114001500_AddPaymentAllocations'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114001500_AddPaymentAllocations', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261116001000_AddCustomerReceiptReversals'
)
BEGIN
    CREATE TABLE [CustomerReceiptReversals] (
        [Id] int NOT NULL IDENTITY,
        [CustomerReceiptId] int NOT NULL,
        [ReversalDate] date NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_CustomerReceiptReversals] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerReceiptReversals_CustomerReceipts_CustomerReceiptId] FOREIGN KEY ([CustomerReceiptId]) REFERENCES [CustomerReceipts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerReceiptReversals_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261116001000_AddCustomerReceiptReversals'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerReceiptReversals_CustomerReceiptId] ON [CustomerReceiptReversals] ([CustomerReceiptId]) WHERE [CustomerReceiptId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261116001000_AddCustomerReceiptReversals'
)
BEGIN
    CREATE INDEX [IX_CustomerReceiptReversals_PostedByUserId] ON [CustomerReceiptReversals] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261116001000_AddCustomerReceiptReversals'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261116001000_AddCustomerReceiptReversals', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000100_AddSupplierPaymentReversals'
)
BEGIN
    CREATE TABLE [SupplierPaymentReversals] (
        [Id] int NOT NULL IDENTITY,
        [PurchasePaymentId] int NOT NULL,
        [ReversalDate] date NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [FundsRestoredConfirmed] bit NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_SupplierPaymentReversals] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierPaymentReversals_PurchasePayments_PurchasePaymentId] FOREIGN KEY ([PurchasePaymentId]) REFERENCES [PurchasePayments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierPaymentReversals_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000100_AddSupplierPaymentReversals'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SupplierPaymentReversals_PurchasePaymentId] ON [SupplierPaymentReversals] ([PurchasePaymentId]) WHERE [PurchasePaymentId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000100_AddSupplierPaymentReversals'
)
BEGIN
    CREATE INDEX [IX_SupplierPaymentReversals_PostedByUserId] ON [SupplierPaymentReversals] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000100_AddSupplierPaymentReversals'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261117000100_AddSupplierPaymentReversals', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    CREATE TABLE [BankStatementEntries] (
        [Id] int NOT NULL IDENTITY,
        [BankAccountId] int NOT NULL,
        [TransactionDate] date NOT NULL,
        [Reference] nvarchar(100) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [Direction] nvarchar(3) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [CreatedUtc] datetime2 NOT NULL,
        [CreatedByUserId] int NOT NULL,
        [MatchedSourceKind] nvarchar(40) NULL,
        [MatchedSourceId] int NULL,
        [MatchedUtc] datetime2 NULL,
        [MatchedByUserId] int NULL,
        CONSTRAINT [PK_BankStatementEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BankStatementEntries_MoneyAccounts_BankAccountId] FOREIGN KEY ([BankAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BankStatementEntries_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BankStatementEntries_AspNetUsers_MatchedByUserId] FOREIGN KEY ([MatchedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    EXEC(N'ALTER TABLE [BankStatementEntries] ADD CONSTRAINT [CK_BankStatementEntries_Amount] CHECK ([Amount] > 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BankStatementEntries_BankAccountId_Reference] ON [BankStatementEntries] ([BankAccountId], [Reference]) WHERE [BankAccountId] IS NOT NULL AND [Reference] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BankStatementEntries_BankAccountId_MatchedSourceKind_MatchedSourceId] ON [BankStatementEntries] ([BankAccountId], [MatchedSourceKind], [MatchedSourceId]) WHERE [MatchedSourceKind] IS NOT NULL AND [MatchedSourceId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    CREATE INDEX [IX_BankStatementEntries_CreatedByUserId] ON [BankStatementEntries] ([CreatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    CREATE INDEX [IX_BankStatementEntries_MatchedByUserId] ON [BankStatementEntries] ([MatchedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    CREATE TABLE [BankStatementClosings] (
        [Id] int NOT NULL IDENTITY,
        [BankAccountId] int NOT NULL,
        [ClosingDate] date NOT NULL,
        [ClosingBalance] decimal(18,2) NOT NULL,
        [RecordedUtc] datetime2 NOT NULL,
        [RecordedByUserId] int NOT NULL,
        CONSTRAINT [PK_BankStatementClosings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BankStatementClosings_MoneyAccounts_BankAccountId] FOREIGN KEY ([BankAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BankStatementClosings_AspNetUsers_RecordedByUserId] FOREIGN KEY ([RecordedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    EXEC(N'ALTER TABLE [BankStatementClosings] ADD CONSTRAINT [CK_BankStatementClosings_Balance] CHECK ([ClosingBalance] >= 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_BankStatementClosings_BankAccountId_ClosingDate] ON [BankStatementClosings] ([BankAccountId], [ClosingDate]) WHERE [BankAccountId] IS NOT NULL AND [ClosingDate] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    CREATE INDEX [IX_BankStatementClosings_RecordedByUserId] ON [BankStatementClosings] ([RecordedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000200_AddBankReconciliation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261117000200_AddBankReconciliation', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000300_AddBankStatementMatchAudit'
)
BEGIN
    CREATE TABLE [BankStatementMatchAudits] (
        [Id] int NOT NULL IDENTITY,
        [BankStatementEntryId] int NOT NULL,
        [Action] nvarchar(20) NOT NULL,
        [SourceKind] nvarchar(40) NOT NULL,
        [SourceId] int NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [PerformedByUserId] int NOT NULL,
        [PerformedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_BankStatementMatchAudits] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BankStatementMatchAudits_BankStatementEntries_BankStatementEntryId] FOREIGN KEY ([BankStatementEntryId]) REFERENCES [BankStatementEntries] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BankStatementMatchAudits_AspNetUsers_PerformedByUserId] FOREIGN KEY ([PerformedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000300_AddBankStatementMatchAudit'
)
BEGIN
    CREATE INDEX [IX_BankStatementMatchAudits_BankStatementEntryId] ON [BankStatementMatchAudits] ([BankStatementEntryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000300_AddBankStatementMatchAudit'
)
BEGIN
    CREATE INDEX [IX_BankStatementMatchAudits_PerformedByUserId] ON [BankStatementMatchAudits] ([PerformedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000300_AddBankStatementMatchAudit'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261117000300_AddBankStatementMatchAudit', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000400_AddInvoiceTaxPostings'
)
BEGIN
    CREATE TABLE [InvoiceTaxPostings] (
        [Id] int NOT NULL IDENTITY,
        [DocumentType] nvarchar(20) NOT NULL,
        [DocumentId] int NOT NULL,
        [InvoiceDate] date NOT NULL,
        [InvoiceNumber] nvarchar(60) NOT NULL,
        [SellerGstin] nvarchar(15) NOT NULL,
        [BuyerGstin] nvarchar(15) NOT NULL,
        [SellerStateCode] nvarchar(2) NOT NULL,
        [PlaceOfSupplyStateCode] nvarchar(2) NOT NULL,
        [TaxMode] nvarchar(20) NOT NULL,
        [TdsSection] nvarchar(60) NOT NULL,
        [TdsRate] decimal(7,3) NOT NULL,
        [TaxableAmount] decimal(18,2) NOT NULL,
        [Cgst] decimal(18,2) NOT NULL,
        [Sgst] decimal(18,2) NOT NULL,
        [Igst] decimal(18,2) NOT NULL,
        [GstTotal] decimal(18,2) NOT NULL,
        [InvoiceTotal] decimal(18,2) NOT NULL,
        [EstimatedTds] decimal(18,2) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_InvoiceTaxPostings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoiceTaxPostings_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000400_AddInvoiceTaxPostings'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InvoiceTaxPostings_DocumentType_DocumentId] ON [InvoiceTaxPostings] ([DocumentType], [DocumentId]) WHERE [DocumentType] IS NOT NULL AND [DocumentId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000400_AddInvoiceTaxPostings'
)
BEGIN
    CREATE INDEX [IX_InvoiceTaxPostings_InvoiceDate] ON [InvoiceTaxPostings] ([InvoiceDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000400_AddInvoiceTaxPostings'
)
BEGIN
    CREATE INDEX [IX_InvoiceTaxPostings_PostedByUserId] ON [InvoiceTaxPostings] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000400_AddInvoiceTaxPostings'
)
BEGIN
    CREATE TABLE [InvoiceTaxLines] (
        [Id] int NOT NULL IDENTITY,
        [InvoiceTaxPostingId] int NOT NULL,
        [SourceLineId] int NOT NULL,
        [HsnSac] nvarchar(8) NOT NULL,
        [TaxableAmount] decimal(18,2) NOT NULL,
        [GstRate] decimal(7,3) NOT NULL,
        [Cgst] decimal(18,2) NOT NULL,
        [Sgst] decimal(18,2) NOT NULL,
        [Igst] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_InvoiceTaxLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoiceTaxLines_InvoiceTaxPostings_InvoiceTaxPostingId] FOREIGN KEY ([InvoiceTaxPostingId]) REFERENCES [InvoiceTaxPostings] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000400_AddInvoiceTaxPostings'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InvoiceTaxLines_InvoiceTaxPostingId_SourceLineId] ON [InvoiceTaxLines] ([InvoiceTaxPostingId], [SourceLineId]) WHERE [InvoiceTaxPostingId] IS NOT NULL AND [SourceLineId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117000400_AddInvoiceTaxPostings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261117000400_AddInvoiceTaxPostings', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    CREATE TABLE [InvoiceTaxAdjustments] (
        [Id] int NOT NULL IDENTITY,
        [InvoiceTaxPostingId] int NOT NULL,
        [SourceType] nvarchar(20) NOT NULL,
        [SourceId] int NOT NULL,
        [SourceNumber] nvarchar(60) NOT NULL,
        [AdjustmentDate] date NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [TaxableAmount] decimal(18,2) NOT NULL,
        [Cgst] decimal(18,2) NOT NULL,
        [Sgst] decimal(18,2) NOT NULL,
        [Igst] decimal(18,2) NOT NULL,
        [PostedByUserId] int NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_InvoiceTaxAdjustments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoiceTaxAdjustments_InvoiceTaxPostings_InvoiceTaxPostingId] FOREIGN KEY ([InvoiceTaxPostingId]) REFERENCES [InvoiceTaxPostings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_InvoiceTaxAdjustments_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    CREATE INDEX [IX_InvoiceTaxAdjustments_InvoiceTaxPostingId] ON [InvoiceTaxAdjustments] ([InvoiceTaxPostingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    CREATE INDEX [IX_InvoiceTaxAdjustments_PostedByUserId] ON [InvoiceTaxAdjustments] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InvoiceTaxAdjustments_SourceType_SourceId] ON [InvoiceTaxAdjustments] ([SourceType], [SourceId]) WHERE [SourceType] IS NOT NULL AND [SourceId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    CREATE TABLE [InvoiceTaxAdjustmentLines] (
        [Id] int NOT NULL IDENTITY,
        [InvoiceTaxAdjustmentId] int NOT NULL,
        [SourceLineId] int NOT NULL,
        [TaxableAmount] decimal(18,2) NOT NULL,
        [Cgst] decimal(18,2) NOT NULL,
        [Sgst] decimal(18,2) NOT NULL,
        [Igst] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_InvoiceTaxAdjustmentLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoiceTaxAdjustmentLines_InvoiceTaxAdjustments_InvoiceTaxAdjustmentId] FOREIGN KEY ([InvoiceTaxAdjustmentId]) REFERENCES [InvoiceTaxAdjustments] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InvoiceTaxAdjustmentLines_InvoiceTaxAdjustmentId_SourceLineId] ON [InvoiceTaxAdjustmentLines] ([InvoiceTaxAdjustmentId], [SourceLineId]) WHERE [InvoiceTaxAdjustmentId] IS NOT NULL AND [SourceLineId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    CREATE TABLE [SupplierTdsWithholdings] (
        [Id] int NOT NULL IDENTITY,
        [PurchaseInvoiceId] int NOT NULL,
        [InvoiceTaxPostingId] int NOT NULL,
        [DeductionDate] date NOT NULL,
        [Section] nvarchar(60) NOT NULL,
        [Reference] nvarchar(100) NOT NULL,
        [TaxableBase] decimal(18,2) NOT NULL,
        [Rate] decimal(7,3) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_SupplierTdsWithholdings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SupplierTdsWithholdings_PurchaseInvoices_PurchaseInvoiceId] FOREIGN KEY ([PurchaseInvoiceId]) REFERENCES [PurchaseInvoices] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierTdsWithholdings_InvoiceTaxPostings_InvoiceTaxPostingId] FOREIGN KEY ([InvoiceTaxPostingId]) REFERENCES [InvoiceTaxPostings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierTdsWithholdings_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SupplierTdsWithholdings_PurchaseInvoiceId] ON [SupplierTdsWithholdings] ([PurchaseInvoiceId]) WHERE [PurchaseInvoiceId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SupplierTdsWithholdings_InvoiceTaxPostingId] ON [SupplierTdsWithholdings] ([InvoiceTaxPostingId]) WHERE [InvoiceTaxPostingId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SupplierTdsWithholdings_Reference] ON [SupplierTdsWithholdings] ([Reference]) WHERE [Reference] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    CREATE INDEX [IX_SupplierTdsWithholdings_PostedByUserId] ON [SupplierTdsWithholdings] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118000100_AddTaxAdjustmentsAndSupplierTds'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261118000100_AddTaxAdjustmentsAndSupplierTds', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    CREATE TABLE [MaterialClassifications] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Level] nvarchar(20) NOT NULL,
        [ParentId] int NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_MaterialClassifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MaterialClassifications_MaterialClassifications_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [MaterialClassifications] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    CREATE TABLE [MaterialUnits] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        [Symbol] nvarchar(20) NOT NULL,
        [UnitType] nvarchar(30) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_MaterialUnits] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    ALTER TABLE [Materials] ADD [ClassificationId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    ALTER TABLE [Materials] ADD [UnitId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MaterialClassifications_Code] ON [MaterialClassifications] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    CREATE INDEX [IX_MaterialClassifications_ParentId] ON [MaterialClassifications] ([ParentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MaterialUnits_Code] ON [MaterialUnits] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    CREATE INDEX [IX_Materials_ClassificationId] ON [Materials] ([ClassificationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    CREATE INDEX [IX_Materials_UnitId] ON [Materials] ([UnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    ALTER TABLE [Materials] ADD CONSTRAINT [FK_Materials_MaterialClassifications_ClassificationId] FOREIGN KEY ([ClassificationId]) REFERENCES [MaterialClassifications] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    ALTER TABLE [Materials] ADD CONSTRAINT [FK_Materials_MaterialUnits_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [MaterialUnits] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119000100_AddMaterialClassificationAndUnits'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261119000100_AddMaterialClassificationAndUnits', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123000100_AddUniquePartyMobileNumbers'
)
BEGIN
    DECLARE @normalized TABLE (
        PartyType char(1) NOT NULL, Id int NOT NULL, Phone nvarchar(20) NOT NULL,
        PRIMARY KEY (PartyType, Id)
    );

    INSERT INTO @normalized (PartyType, Id, Phone)
    SELECT PartyType, Id, CASE
        WHEN LEN(Number) = 10
            AND Number COLLATE Latin1_General_100_BIN2 LIKE '[6-9]%'
            AND Number COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%'
        THEN Number
        ELSE LTRIM(RTRIM(Phone))
    END
    FROM (
        SELECT 'C' AS PartyType, Id, Phone FROM dbo.Customers
        UNION ALL
        SELECT 'S', Id, Phone FROM dbo.Suppliers
    ) AS parties
    CROSS APPLY (VALUES (REPLACE(REPLACE(Phone, ' ', ''), '-', ''))) AS compact(Value)
    CROSS APPLY (VALUES (CASE WHEN LEFT(compact.Value, 3) = '+91'
        THEN SUBSTRING(compact.Value, 4, 20) ELSE compact.Value END)) AS local(Number);

    IF EXISTS (
        SELECT Phone FROM @normalized
        WHERE Phone <> ''
        GROUP BY Phone HAVING COUNT(*) > 1
    )
        THROW 51010, 'Duplicate customer/supplier mobile numbers must be corrected before migration.', 1;

    UPDATE c SET Phone = n.Phone
    FROM dbo.Customers AS c INNER JOIN @normalized AS n ON n.PartyType = 'C' AND n.Id = c.Id
    WHERE c.Phone <> n.Phone;

    UPDATE s SET Phone = n.Phone
    FROM dbo.Suppliers AS s INNER JOIN @normalized AS n ON n.PartyType = 'S' AND n.Id = s.Id
    WHERE s.Phone <> n.Phone;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123000100_AddUniquePartyMobileNumbers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Customers_Phone] ON [Customers] ([Phone]) WHERE [Phone] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123000100_AddUniquePartyMobileNumbers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Suppliers_Phone] ON [Suppliers] ([Phone]) WHERE [Phone] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123000100_AddUniquePartyMobileNumbers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261123000100_AddUniquePartyMobileNumbers', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000100_AddWarehouseMaster'
)
BEGIN
    CREATE TABLE [Warehouses] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Location] nvarchar(200) NOT NULL,
        [SupervisorName] nvarchar(120) NOT NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Warehouses] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000100_AddWarehouseMaster'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Warehouses_Code] ON [Warehouses] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000100_AddWarehouseMaster'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129000100_AddWarehouseMaster', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    DROP INDEX [IX_OpeningStockEntries_SiteId_MaterialId] ON [OpeningStockEntries];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[OpeningStockEntries]') AND [c].[name] = N'SiteId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [OpeningStockEntries] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [OpeningStockEntries] ALTER COLUMN [SiteId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    ALTER TABLE [OpeningStockEntries] ADD [WarehouseId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    ALTER TABLE [OpeningStockEntries] ADD CONSTRAINT [FK_OpeningStockEntries_Warehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouses] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    EXEC(N'ALTER TABLE [OpeningStockEntries] ADD CONSTRAINT [CK_OpeningStock_Location] CHECK (([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OpeningStockEntries_SiteId_MaterialId] ON [OpeningStockEntries] ([SiteId], [MaterialId]) WHERE [SiteId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OpeningStockEntries_WarehouseId_MaterialId] ON [OpeningStockEntries] ([WarehouseId], [MaterialId]) WHERE [WarehouseId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000200_EnableWarehouseOpeningStock'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129000200_EnableWarehouseOpeningStock', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] DROP CONSTRAINT [FK_PurchaseInvoices_Sites_SiteId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    DROP INDEX [IX_PurchaseInvoices_SiteId] ON [PurchaseInvoices];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PurchaseInvoices]') AND [c].[name] = N'SiteId');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [PurchaseInvoices] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [PurchaseInvoices] ALTER COLUMN [SiteId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] ADD [WarehouseId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    CREATE INDEX [IX_PurchaseInvoices_SiteId] ON [PurchaseInvoices] ([SiteId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    CREATE INDEX [IX_PurchaseInvoices_WarehouseId] ON [PurchaseInvoices] ([WarehouseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] ADD CONSTRAINT [FK_PurchaseInvoices_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] ADD CONSTRAINT [FK_PurchaseInvoices_Warehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouses] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    EXEC(N'ALTER TABLE [PurchaseInvoices] ADD CONSTRAINT [CK_PurchaseInvoices_Location] CHECK (([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000300_EnableWarehousePurchases'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129000300_EnableWarehousePurchases', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE TABLE [MaterialTransfers] (
        [Id] int NOT NULL IDENTITY,
        [RequestId] uniqueidentifier NOT NULL,
        [FromSiteId] int NULL,
        [FromWarehouseId] int NULL,
        [ToSiteId] int NULL,
        [ToWarehouseId] int NULL,
        [MaterialId] int NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        [Value] decimal(18,2) NOT NULL,
        [RemainingQuantity] decimal(18,3) NOT NULL,
        [RemainingValue] decimal(18,2) NOT NULL,
        [Unit] nvarchar(30) NOT NULL,
        [Remarks] nvarchar(200) NOT NULL,
        [DispatchedUtc] datetime2 NOT NULL,
        [DispatchedByUserId] int NOT NULL,
        CONSTRAINT [PK_MaterialTransfers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MaterialTransfers_Source] CHECK (([FromSiteId] IS NOT NULL AND [FromWarehouseId] IS NULL) OR ([FromSiteId] IS NULL AND [FromWarehouseId] IS NOT NULL)),
        CONSTRAINT [CK_MaterialTransfers_Destination] CHECK (([ToSiteId] IS NOT NULL AND [ToWarehouseId] IS NULL) OR ([ToSiteId] IS NULL AND [ToWarehouseId] IS NOT NULL)),
        CONSTRAINT [CK_MaterialTransfers_Different] CHECK (([FromSiteId] IS NULL OR [ToSiteId] IS NULL OR [FromSiteId] <> [ToSiteId]) AND ([FromWarehouseId] IS NULL OR [ToWarehouseId] IS NULL OR [FromWarehouseId] <> [ToWarehouseId])),
        CONSTRAINT [CK_MaterialTransfers_Quantity] CHECK (CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([RemainingQuantity] AS decimal(18,3)) >= 0 AND CAST([RemainingQuantity] AS decimal(18,3)) <= CAST([Quantity] AS decimal(18,3))),
        CONSTRAINT [CK_MaterialTransfers_Value] CHECK (CAST([Value] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) >= 0 AND CAST([RemainingValue] AS decimal(18,2)) <= CAST([Value] AS decimal(18,2)) AND (CAST([RemainingQuantity] AS decimal(18,3)) > 0 OR CAST([RemainingValue] AS decimal(18,2)) = 0)),
        CONSTRAINT [FK_MaterialTransfers_Sites_FromSiteId] FOREIGN KEY ([FromSiteId]) REFERENCES [Sites] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MaterialTransfers_Warehouses_FromWarehouseId] FOREIGN KEY ([FromWarehouseId]) REFERENCES [Warehouses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MaterialTransfers_Sites_ToSiteId] FOREIGN KEY ([ToSiteId]) REFERENCES [Sites] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MaterialTransfers_Warehouses_ToWarehouseId] FOREIGN KEY ([ToWarehouseId]) REFERENCES [Warehouses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MaterialTransfers_Materials_MaterialId] FOREIGN KEY ([MaterialId]) REFERENCES [Materials] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MaterialTransfers_AspNetUsers_DispatchedByUserId] FOREIGN KEY ([DispatchedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MaterialTransfers_RequestId] ON [MaterialTransfers] ([RequestId]) WHERE [RequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransfers_FromSiteId_MaterialId] ON [MaterialTransfers] ([FromSiteId], [MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransfers_FromWarehouseId_MaterialId] ON [MaterialTransfers] ([FromWarehouseId], [MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransfers_ToSiteId_MaterialId] ON [MaterialTransfers] ([ToSiteId], [MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransfers_ToWarehouseId_MaterialId] ON [MaterialTransfers] ([ToWarehouseId], [MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransfers_MaterialId] ON [MaterialTransfers] ([MaterialId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransfers_DispatchedByUserId] ON [MaterialTransfers] ([DispatchedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE TABLE [MaterialTransferEvents] (
        [Id] int NOT NULL IDENTITY,
        [TransferId] int NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [Quantity] decimal(18,3) NOT NULL,
        [Value] decimal(18,2) NOT NULL,
        [Remarks] nvarchar(200) NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_MaterialTransferEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MaterialTransferEvents_Kind] CHECK ([Kind] IN ('Received','Shortage','Damage')),
        CONSTRAINT [CK_MaterialTransferEvents_QuantityValue] CHECK (CAST([Quantity] AS decimal(18,3)) > 0 AND CAST([Value] AS decimal(18,2)) >= 0),
        CONSTRAINT [FK_MaterialTransferEvents_MaterialTransfers_TransferId] FOREIGN KEY ([TransferId]) REFERENCES [MaterialTransfers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MaterialTransferEvents_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MaterialTransferEvents_RequestId] ON [MaterialTransferEvents] ([RequestId]) WHERE [RequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransferEvents_TransferId] ON [MaterialTransferEvents] ([TransferId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    CREATE INDEX [IX_MaterialTransferEvents_PostedByUserId] ON [MaterialTransferEvents] ([PostedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000400_AddMaterialTransfers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129000400_AddMaterialTransfers', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000500_SnapshotMaterialIssueCost'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [IssueCost] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000500_SnapshotMaterialIssueCost'
)
BEGIN
    EXEC(N'ALTER TABLE [StockMovements] ADD CONSTRAINT [CK_StockMovements_IssueCost] CHECK ([IssueCost] IS NULL OR ([Kind] = 2 AND CAST([IssueCost] AS decimal(18,2)) >= 0))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000500_SnapshotMaterialIssueCost'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129000500_SnapshotMaterialIssueCost', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000600_GroupMaterialTransferVouchers'
)
BEGIN
    CREATE TABLE [MaterialTransferVouchers] (
        [Id] int NOT NULL IDENTITY,
        [RequestId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_MaterialTransferVouchers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000600_GroupMaterialTransferVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MaterialTransferVouchers_RequestId] ON [MaterialTransferVouchers] ([RequestId]) WHERE [RequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000600_GroupMaterialTransferVouchers'
)
BEGIN
    ALTER TABLE [MaterialTransfers] ADD [VoucherId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000600_GroupMaterialTransferVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MaterialTransfers_VoucherId_MaterialId] ON [MaterialTransfers] ([VoucherId], [MaterialId]) WHERE [VoucherId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000600_GroupMaterialTransferVouchers'
)
BEGIN
    ALTER TABLE [MaterialTransfers] ADD CONSTRAINT [FK_MaterialTransfers_MaterialTransferVouchers_VoucherId] FOREIGN KEY ([VoucherId]) REFERENCES [MaterialTransferVouchers] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129000600_GroupMaterialTransferVouchers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129000600_GroupMaterialTransferVouchers', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000100_GroupSiteMaterialIssues'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [IssueVoucherId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000100_GroupSiteMaterialIssues'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [IssueRequestId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000100_GroupSiteMaterialIssues'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_IssueVoucherId_MaterialId] ON [StockMovements] ([IssueVoucherId], [MaterialId]) WHERE [IssueVoucherId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000100_GroupSiteMaterialIssues'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_IssueRequestId] ON [StockMovements] ([IssueRequestId]) WHERE [IssueRequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000100_GroupSiteMaterialIssues'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_StockMovements_IssueVoucherId] FOREIGN KEY ([IssueVoucherId]) REFERENCES [StockMovements] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000100_GroupSiteMaterialIssues'
)
BEGIN
    EXEC(N'ALTER TABLE [StockMovements] ADD CONSTRAINT [CK_StockMovements_IssueVoucher] CHECK (([IssueVoucherId] IS NULL OR ([Kind] = 2 AND [IssueVoucherId] <> [Id] AND [IssueRequestId] IS NULL)) AND ([IssueRequestId] IS NULL OR [Kind] = 2))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000100_GroupSiteMaterialIssues'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130000100_GroupSiteMaterialIssues', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000200_GroupPurchaseReturnVouchers'
)
BEGIN
    ALTER TABLE [PurchaseReturns] ADD [VoucherId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000200_GroupPurchaseReturnVouchers'
)
BEGIN
    ALTER TABLE [PurchaseReturns] ADD [RequestId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000200_GroupPurchaseReturnVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchaseReturns_VoucherId_PurchaseInvoiceLineId] ON [PurchaseReturns] ([VoucherId], [PurchaseInvoiceLineId]) WHERE [VoucherId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000200_GroupPurchaseReturnVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchaseReturns_RequestId] ON [PurchaseReturns] ([RequestId]) WHERE [RequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000200_GroupPurchaseReturnVouchers'
)
BEGIN
    ALTER TABLE [PurchaseReturns] ADD CONSTRAINT [FK_PurchaseReturns_PurchaseReturns_VoucherId] FOREIGN KEY ([VoucherId]) REFERENCES [PurchaseReturns] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000200_GroupPurchaseReturnVouchers'
)
BEGIN
    EXEC(N'ALTER TABLE [PurchaseReturns] ADD CONSTRAINT [CK_PurchaseReturns_Voucher] CHECK ([VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000200_GroupPurchaseReturnVouchers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130000200_GroupPurchaseReturnVouchers', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000300_GroupOpeningStockVouchers'
)
BEGIN
    ALTER TABLE [OpeningStockEntries] ADD [VoucherId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000300_GroupOpeningStockVouchers'
)
BEGIN
    ALTER TABLE [OpeningStockEntries] ADD [RequestId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000300_GroupOpeningStockVouchers'
)
BEGIN
    CREATE INDEX [IX_OpeningStockEntries_VoucherId] ON [OpeningStockEntries] ([VoucherId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000300_GroupOpeningStockVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_OpeningStockEntries_RequestId] ON [OpeningStockEntries] ([RequestId]) WHERE [RequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000300_GroupOpeningStockVouchers'
)
BEGIN
    ALTER TABLE [OpeningStockEntries] ADD CONSTRAINT [FK_OpeningStockEntries_OpeningStockEntries_VoucherId] FOREIGN KEY ([VoucherId]) REFERENCES [OpeningStockEntries] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000300_GroupOpeningStockVouchers'
)
BEGIN
    EXEC(N'ALTER TABLE [OpeningStockEntries] ADD CONSTRAINT [CK_OpeningStock_Voucher] CHECK ([VoucherId] IS NULL OR ([VoucherId] <> [Id] AND [RequestId] IS NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000300_GroupOpeningStockVouchers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130000300_GroupOpeningStockVouchers', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    ALTER TABLE [StockMovements] DROP CONSTRAINT [FK_StockMovements_Sites_SiteId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    DROP INDEX [IX_StockMovements_SiteId_MaterialId_Id] ON [StockMovements];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockMovements]') AND [c].[name] = N'SiteId');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [StockMovements] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [StockMovements] ALTER COLUMN [SiteId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    CREATE INDEX [IX_StockMovements_SiteId_MaterialId_Id] ON [StockMovements] ([SiteId], [MaterialId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_Sites_SiteId] FOREIGN KEY ([SiteId]) REFERENCES [Sites] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [WarehouseId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [AdjustmentVoucherId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [AdjustmentRequestId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    CREATE INDEX [IX_StockMovements_WarehouseId_MaterialId_Id] ON [StockMovements] ([WarehouseId], [MaterialId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_AdjustmentVoucherId_MaterialId] ON [StockMovements] ([AdjustmentVoucherId], [MaterialId]) WHERE [AdjustmentVoucherId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_AdjustmentRequestId] ON [StockMovements] ([AdjustmentRequestId]) WHERE [AdjustmentRequestId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_Warehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouses] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_StockMovements_AdjustmentVoucherId] FOREIGN KEY ([AdjustmentVoucherId]) REFERENCES [StockMovements] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    EXEC(N'ALTER TABLE [StockMovements] ADD CONSTRAINT [CK_StockMovements_Location] CHECK (([SiteId] IS NOT NULL AND [WarehouseId] IS NULL) OR ([SiteId] IS NULL AND [WarehouseId] IS NOT NULL AND [Kind] = 1))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    EXEC(N'ALTER TABLE [StockMovements] ADD CONSTRAINT [CK_StockMovements_AdjustmentVoucher] CHECK (([AdjustmentVoucherId] IS NULL OR ([Kind] = 1 AND [AdjustmentVoucherId] <> [Id] AND [AdjustmentRequestId] IS NULL)) AND ([AdjustmentRequestId] IS NULL OR [Kind] = 1))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000400_GroupLocationStockAdjustments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130000400_GroupLocationStockAdjustments', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000500_GroupCustomerReceiptVouchers'
)
BEGIN
    ALTER TABLE [CustomerReceipts] ADD [VoucherId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000500_GroupCustomerReceiptVouchers'
)
BEGIN
    DROP INDEX [IX_CustomerReceipts_Reference] ON [CustomerReceipts];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000500_GroupCustomerReceiptVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerReceipts_Reference] ON [CustomerReceipts] ([Reference]) WHERE [VoucherId] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000500_GroupCustomerReceiptVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerReceipts_VoucherId_RaBillIssueId] ON [CustomerReceipts] ([VoucherId], [RaBillIssueId]) WHERE [VoucherId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000500_GroupCustomerReceiptVouchers'
)
BEGIN
    ALTER TABLE [CustomerReceipts] ADD CONSTRAINT [FK_CustomerReceipts_CustomerReceipts_VoucherId] FOREIGN KEY ([VoucherId]) REFERENCES [CustomerReceipts] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000500_GroupCustomerReceiptVouchers'
)
BEGIN
    EXEC(N'ALTER TABLE [CustomerReceipts] ADD CONSTRAINT [CK_CustomerReceipts_Voucher] CHECK ([VoucherId] IS NULL OR [VoucherId] <> [Id])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000500_GroupCustomerReceiptVouchers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130000500_GroupCustomerReceiptVouchers', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000600_GroupSupplierPaymentVouchers'
)
BEGIN
    ALTER TABLE [PurchasePayments] ADD [VoucherId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000600_GroupSupplierPaymentVouchers'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchasePayments_VoucherId_PurchaseInvoiceId] ON [PurchasePayments] ([VoucherId], [PurchaseInvoiceId]) WHERE [VoucherId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000600_GroupSupplierPaymentVouchers'
)
BEGIN
    ALTER TABLE [PurchasePayments] ADD CONSTRAINT [FK_PurchasePayments_PurchasePayments_VoucherId] FOREIGN KEY ([VoucherId]) REFERENCES [PurchasePayments] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000600_GroupSupplierPaymentVouchers'
)
BEGIN
    EXEC(N'ALTER TABLE [PurchasePayments] ADD CONSTRAINT [CK_PurchasePayments_Voucher] CHECK ([VoucherId] IS NULL OR [VoucherId] <> [Id])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130000600_GroupSupplierPaymentVouchers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130000600_GroupSupplierPaymentVouchers', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000100_LinkProjectCustomer'
)
BEGIN
    ALTER TABLE [Projects] ADD [CustomerId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000100_LinkProjectCustomer'
)
BEGIN
    CREATE INDEX [IX_Projects_CustomerId] ON [Projects] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000100_LinkProjectCustomer'
)
BEGIN
    ALTER TABLE [Projects] ADD CONSTRAINT [FK_Projects_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000100_LinkProjectCustomer'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201000100_LinkProjectCustomer', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    IF EXISTS (SELECT 1 FROM Projects WHERE CustomerId IS NULL) THROW 51024, 'Resolve unlinked projects before applying the mandatory client migration.', 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    ALTER TABLE [Projects] DROP CONSTRAINT [FK_Projects_Customers_CustomerId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    DROP INDEX [IX_Projects_CustomerId] ON [Projects];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Projects]') AND [c].[name] = N'CustomerId');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [Projects] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [Projects] ALTER COLUMN [CustomerId] int NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Projects]') AND [c].[name] = N'ClientName');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [Projects] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [Projects] DROP COLUMN [ClientName];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    CREATE INDEX [IX_Projects_CustomerId] ON [Projects] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    ALTER TABLE [Projects] ADD CONSTRAINT [FK_Projects_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000200_RequireProjectClient'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201000200_RequireProjectClient', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000300_ProjectFinancialClosure'
)
BEGIN
    ALTER TABLE [Projects] ADD [FinanciallyClosedUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000300_ProjectFinancialClosure'
)
BEGIN
    EXEC(N'ALTER TABLE [Projects] ADD CONSTRAINT [CK_Projects_FinanciallyClosed] CHECK ([FinanciallyClosedUtc] IS NULL OR [IsActive] = 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000300_ProjectFinancialClosure'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201000300_ProjectFinancialClosure', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000400_ProjectFinancialHistory'
)
BEGIN
    CREATE TABLE [ProjectFinancialEvents] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [Action] nvarchar(20) NOT NULL,
        [Reason] nvarchar(200) NOT NULL,
        [PerformedByUserId] int NOT NULL,
        [PerformedUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_ProjectFinancialEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProjectFinancialEvents_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [Projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProjectFinancialEvents_AspNetUsers_PerformedByUserId] FOREIGN KEY ([PerformedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000400_ProjectFinancialHistory'
)
BEGIN
    CREATE INDEX [IX_ProjectFinancialEvents_ProjectId] ON [ProjectFinancialEvents] ([ProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000400_ProjectFinancialHistory'
)
BEGIN
    CREATE INDEX [IX_ProjectFinancialEvents_PerformedByUserId] ON [ProjectFinancialEvents] ([PerformedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201000400_ProjectFinancialHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201000400_ProjectFinancialHistory', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] ADD [CancelledUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] ADD [CancelledByUserId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] ADD [CancellationReason] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    EXEC(N'ALTER TABLE [PurchaseInvoices] ADD CONSTRAINT [CK_PurchaseInvoices_Cancellation] CHECK ([CancelledUtc] IS NULL AND [CancelledByUserId] IS NULL AND [CancellationReason] IS NULL OR [CancelledUtc] IS NOT NULL AND [CancelledByUserId] IS NOT NULL AND [CancellationReason] IS NOT NULL)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    CREATE INDEX [IX_PurchaseInvoices_CancelledByUserId] ON [PurchaseInvoices] ([CancelledByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    ALTER TABLE [PurchaseInvoices] ADD CONSTRAINT [FK_PurchaseInvoices_AspNetUsers_CancelledByUserId] FOREIGN KEY ([CancelledByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    DROP INDEX [IX_PurchaseInvoices_SupplierId_InvoiceNumber] ON [PurchaseInvoices];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PurchaseInvoices_SupplierId_InvoiceNumber] ON [PurchaseInvoices] ([SupplierId], [InvoiceNumber]) WHERE [CancelledUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202000100_PurchaseDraftCancellation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202000100_PurchaseDraftCancellation', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261228141000_DirectCustomerCashEntries'
)
BEGIN
    CREATE TABLE [CustomerCashEntries] (
        [Id] int NOT NULL IDENTITY,
        [CustomerId] int NOT NULL,
        [MoneyAccountId] int NOT NULL,
        [Direction] nvarchar(3) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [EntryDate] date NOT NULL,
        [Reference] nvarchar(100) NOT NULL,
        [Notes] nvarchar(300) NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_CustomerCashEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CustomerCashEntries_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_CustomerCashEntries_Direction] CHECK ([Direction] IN ('In','Out')),
        CONSTRAINT [FK_CustomerCashEntries_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerCashEntries_MoneyAccounts_MoneyAccountId] FOREIGN KEY ([MoneyAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CustomerCashEntries_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
    CREATE INDEX [IX_CustomerCashEntries_CustomerId] ON [CustomerCashEntries] ([CustomerId]);
    CREATE INDEX [IX_CustomerCashEntries_MoneyAccountId] ON [CustomerCashEntries] ([MoneyAccountId]);
    CREATE INDEX [IX_CustomerCashEntries_PostedByUserId] ON [CustomerCashEntries] ([PostedByUserId]);
    CREATE UNIQUE INDEX [IX_CustomerCashEntries_RequestId] ON [CustomerCashEntries] ([RequestId]);
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261228141000_DirectCustomerCashEntries', N'10.0.15');
END;
COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20261229112500_LinkCustomerCashProject')
BEGIN
    ALTER TABLE [CustomerCashEntries] ADD [ProjectId] int NULL;
    CREATE INDEX [IX_CustomerCashEntries_ProjectId] ON [CustomerCashEntries] ([ProjectId]);
    ALTER TABLE [CustomerCashEntries] ADD CONSTRAINT [FK_CustomerCashEntries_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [Projects] ([Id]) ON DELETE NO ACTION;
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion]) VALUES (N'20261229112500_LinkCustomerCashProject', N'10.0.15');
END;
COMMIT;
GO


BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261229114200_DirectSupplierCashEntries'
)
BEGIN
    CREATE TABLE [SupplierCashEntries] (
        [Id] int NOT NULL IDENTITY,
        [SupplierId] int NOT NULL,
        [MoneyAccountId] int NOT NULL,
        [Direction] nvarchar(3) NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [EntryDate] date NOT NULL,
        [Reference] nvarchar(100) NOT NULL,
        [Notes] nvarchar(300) NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [PostedUtc] datetime2 NOT NULL,
        [PostedByUserId] int NOT NULL,
        CONSTRAINT [PK_SupplierCashEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SupplierCashEntries_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_SupplierCashEntries_Direction] CHECK ([Direction] IN ('In','Out')),
        CONSTRAINT [FK_SupplierCashEntries_Suppliers_SupplierId] FOREIGN KEY ([SupplierId]) REFERENCES [Suppliers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierCashEntries_MoneyAccounts_MoneyAccountId] FOREIGN KEY ([MoneyAccountId]) REFERENCES [MoneyAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SupplierCashEntries_AspNetUsers_PostedByUserId] FOREIGN KEY ([PostedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
    CREATE INDEX [IX_SupplierCashEntries_SupplierId] ON [SupplierCashEntries] ([SupplierId]);
    CREATE INDEX [IX_SupplierCashEntries_MoneyAccountId] ON [SupplierCashEntries] ([MoneyAccountId]);
    CREATE INDEX [IX_SupplierCashEntries_PostedByUserId] ON [SupplierCashEntries] ([PostedByUserId]);
    CREATE UNIQUE INDEX [IX_SupplierCashEntries_RequestId] ON [SupplierCashEntries] ([RequestId]);
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261229114200_DirectSupplierCashEntries', N'10.0.15');
END;
COMMIT;
GO

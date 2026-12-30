using HSquare.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>
/// Idempotent upgrade (SQL Server and MySQL / MariaDB) to common customers / brokers and Customer and Plot Mapping:
///  - Plot: PlotName, Cent, RatePerCent (Cent and rate are worked out once from the old sq.ft values);
///  - Customer / Broker no longer belong to a layout (the old LayoutId column is kept, but is optional and unused);
///  - every old plot sale gets a mapping header; plots assigned only on the old customer form become mappings too;
///  - BrokerCommission: Basis (per plot or per customer). PlotSaleId / PlotId become optional, as a customer commission covers several plots;
///  - public website: Plot.Dimensions, the website fields of PropertyLayout, and the Enquiry table.
///  - partnership: the Partner and LayoutPartner tables, and PartnerId (who paid / collected) on the money tables;
///  - FinancePerson.IsOwn: own money, not borrowed; ExtraType / ExtraPercent / ReturnBy: the agreed extra; FinanceTransaction.IsExtra;
///  - MappingFile: the agreement files of a Customer and Plot Mapping;
///  - CustomerPlotMapping.AgreementStart / AgreementEnd and the PlotInstallment table (payment plan of a plot);
///  - PlotSale.RegistrationDate, and NextDueDate / NextDueTotal (next payment date);
///  - PlotSale.Cancel… and RefundBy (booking cancellation), and CustomerTransaction.CancelledSaleId (refund of a cancelled booking);
///  - CustomerPlotMapping.EnquiryId: the website enquiry that became this booking;
///  - PlotSale.SoldOn: from this date the price and agreement are locked;
///  - CompanyInfo: our own address, contact and bank details (one row);
///  - PropertyLayout land details (survey no., patta, village …, purchase deed) and the LandFile table (land documents).
/// Nothing is deleted.
/// </summary>
public static class MappingUpgrade
{
    private static readonly (string Table, string Column, string SqlServer, string MySql)[] Columns =
    {
        ("Plot",     "PlotName",        "NVARCHAR(150) NULL", "varchar(150) NULL"),
        ("Plot",     "Cent",            "DECIMAL(18,3) NULL", "decimal(18,3) NULL"),
        ("Plot",     "RatePerCent",     "DECIMAL(18,2) NULL", "decimal(18,2) NULL"),
        ("PlotSale", "MappingId",       "INT NULL",           "int NULL"),
        ("PlotSale", "ActivePlotId",    "INT NULL",           "int NULL"),
        ("PlotSale", "CalculationType", "NVARCHAR(20) NULL",  "varchar(20) NULL"),
        ("PlotSale", "Cent",            "DECIMAL(18,3) NULL", "decimal(18,3) NULL"),
        ("PlotSale", "RatePerCent",     "DECIMAL(18,2) NULL", "decimal(18,2) NULL"),
        ("PlotSale", "RegistrationDate", "DATE NULL",         "date NULL"),
        ("PlotSale", "NextDueDate",     "DATE NULL",          "date NULL"),
        ("PlotSale", "NextDueTotal",    "DECIMAL(18,2) NULL", "decimal(18,2) NULL"),
        ("PlotSale", "CancelledOn",     "DATE NULL",          "date NULL"),
        ("PlotSale", "CancelReason",    "NVARCHAR(300) NULL", "varchar(300) NULL"),
        ("PlotSale", "CancelCharge",    "DECIMAL(18,2) NULL", "decimal(18,2) NULL"),
        ("PlotSale", "RefundBy",        "DATE NULL",          "date NULL"),
        ("PlotSale", "CancelledBy",     "NVARCHAR(100) NULL", "varchar(100) NULL"),
        ("PlotSale", "SoldOn",          "DATE NULL",          "date NULL"),
        ("CustomerTransaction", "CancelledSaleId", "INT NULL", "int NULL"),
        ("BrokerCommission", "Basis",   "NVARCHAR(20) NULL",  "varchar(20) NULL"),
        ("Plot",           "Dimensions",    "NVARCHAR(100) NULL",     "varchar(100) NULL"),
        ("PropertyLayout", "ShowOnWebsite", "BIT NOT NULL DEFAULT 1", "tinyint(1) NOT NULL DEFAULT 1"),
        ("PropertyLayout", "ShowPlanOnWebsite", "BIT NOT NULL DEFAULT 1", "tinyint(1) NOT NULL DEFAULT 1"),
        ("PropertyLayout", "WebsiteText",  "NVARCHAR(1000) NULL",    "varchar(1000) NULL"),
        ("PropertyLayout", "MapLocation",   "NVARCHAR(200) NULL",     "varchar(200) NULL"),
        ("PropertyLayout", "ProjectStage",  "NVARCHAR(20) NULL",      "varchar(20) NULL"),
        ("PropertyLayout", "Address",       "NVARCHAR(500) NULL",     "varchar(500) NULL"),
        ("PropertyLayout", "ApprovalNo",    "NVARCHAR(150) NULL",     "varchar(150) NULL"),
        ("PropertyLayout", "Amenities",     "NVARCHAR(1000) NULL",    "varchar(1000) NULL"),
        ("PropertyLayout", "SurveyNo",      "NVARCHAR(300) NULL",     "varchar(300) NULL"),
        ("PropertyLayout", "PattaNo",       "NVARCHAR(100) NULL",     "varchar(100) NULL"),
        ("PropertyLayout", "Village",       "NVARCHAR(100) NULL",     "varchar(100) NULL"),
        ("PropertyLayout", "Taluk",         "NVARCHAR(100) NULL",     "varchar(100) NULL"),
        ("PropertyLayout", "District",      "NVARCHAR(100) NULL",     "varchar(100) NULL"),
        ("PropertyLayout", "PurchaseDocNo", "NVARCHAR(100) NULL",     "varchar(100) NULL"),
        ("PropertyLayout", "PurchaseRegDate", "DATE NULL",            "date NULL"),
        ("PropertyLayout", "SubRegistrarOffice", "NVARCHAR(150) NULL", "varchar(150) NULL"),
        ("Expense",                 "PartnerId", "INT NULL", "int NULL"),
        ("OwnerPayment",            "PartnerId", "INT NULL", "int NULL"),
        ("CustomerTransaction",     "PartnerId", "INT NULL", "int NULL"),
        ("BrokerCommissionPayment", "PartnerId", "INT NULL", "int NULL"),
        ("FinancePerson",           "PartnerId", "INT NULL", "int NULL"),
        ("FinancePerson",           "IsOwn", "BIT NOT NULL DEFAULT 0", "tinyint(1) NOT NULL DEFAULT 0"),
        ("FinancePerson",           "ExtraType", "NVARCHAR(20) NULL", "varchar(20) NULL"),
        ("FinancePerson",           "ExtraPercent", "DECIMAL(7,3) NOT NULL DEFAULT 0", "decimal(7,3) NOT NULL DEFAULT 0"),
        ("FinancePerson",           "ReturnBy", "DATE NULL", "date NULL"),
        ("FinanceTransaction",      "IsExtra", "BIT NOT NULL DEFAULT 0", "tinyint(1) NOT NULL DEFAULT 0"),
    };

    private class OldAssignment { public int CustomerId { get; set; } public int PlotId { get; set; } public int LayoutId { get; set; } }

    public static void Run(AppDbContext db)
    {
        var sql = db.Database.IsSqlServer();

        foreach (var c in Columns)
        {
            if (ColumnExists(db, c.Table, c.Column)) continue;
            Exec(db, $"ALTER TABLE {c.Table} ADD {c.Column} {(sql ? c.SqlServer : c.MySql)}");
            if (c is ("Plot", "Cent", _, _))
                Exec(db, "UPDATE Plot SET Cent = ROUND(AreaSqFt / 435.6, 3) WHERE AreaSqFt > 0");
            if (c is ("Plot", "RatePerCent", _, _) && ColumnExists(db, "Plot", "RatePerSqFt"))
                Exec(db, "UPDATE Plot SET RatePerCent = ROUND(RatePerSqFt * 435.6, 2) WHERE RatePerSqFt > 0");
            if (c is ("BrokerCommission", "Basis", _, _))   // also brings the stored paid amount in step with the recorded payments, once
                Exec(db, "UPDATE BrokerCommission SET Basis = 'Plot', PaidAmount = COALESCE((SELECT SUM(p.Amount) FROM BrokerCommissionPayment p WHERE p.BrokerCommissionId = BrokerCommission.Id), 0)");
            if (c is ("PlotSale", "SoldOn", _, _))          // plots that are sold already: the date of the last receipt
                Exec(db, "UPDATE PlotSale SET SoldOn = COALESCE((SELECT MAX(t.Date) FROM CustomerTransaction t WHERE t.PlotId = PlotSale.PlotId AND t.CustomerId = PlotSale.CustomerId), SaleDate) WHERE Status = 'Sold' AND NegotiatedPrice > 0");
            if (c is ("CustomerTransaction", "CancelledSaleId", _, _))  // refunds recorded earlier for a cancelled plot, once
                Exec(db, @"UPDATE CustomerTransaction SET CancelledSaleId = (SELECT MAX(s.Id) FROM PlotSale s WHERE s.PlotId = CustomerTransaction.PlotId AND s.CustomerId = CustomerTransaction.CustomerId AND s.Status = 'Cancelled')
  WHERE TransactionType = 'Refund' AND PlotId IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM PlotSale a WHERE a.PlotId = CustomerTransaction.PlotId AND a.CustomerId = CustomerTransaction.CustomerId AND COALESCE(a.Status, '') <> 'Cancelled')");
            if (c is ("FinancePerson", "IsOwn", _, _))     // people with only "Own Investment" entries: own money, not borrowed
                Exec(db, @"UPDATE FinancePerson SET IsOwn = 1 WHERE PartnerId IS NULL
  AND EXISTS (SELECT 1 FROM FinanceTransaction t WHERE t.FinancePersonId = FinancePerson.Id)
  AND NOT EXISTS (SELECT 1 FROM FinanceTransaction t WHERE t.FinancePersonId = FinancePerson.Id AND COALESCE(t.FundingSource, '') <> 'Own Investment')");
        }

        if (sql) SqlServerTables(db); else MySqlTables(db);
        // This table may have been created only just now, so its later columns come after it.
        foreach (var column in new[] { "AgreementStart DATE", "AgreementEnd DATE", "EnquiryId INT" })
            if (!ColumnExists(db, "CustomerPlotMapping", column.Split(' ')[0])) Exec(db, $"ALTER TABLE CustomerPlotMapping ADD {column} NULL");
        foreach (var c in Columns.Where(c => c.Column == "PartnerId")) PartnerKey(db, c.Table);
        MoveOldSales(db);
    }

    private static void Exec(AppDbContext db, string statement) => db.Database.ExecuteSqlRaw(statement);
    private static bool Any(AppDbContext db, string query, params object[] args) => db.Database.SqlQueryRaw<int>(query, args).AsEnumerable().First() > 0;

    private static bool ColumnExists(AppDbContext db, string table, string column) => Any(db,
        "SELECT COUNT(*) AS Value FROM INFORMATION_SCHEMA.COLUMNS WHERE " + (db.Database.IsSqlServer() ? "" : "TABLE_SCHEMA = DATABASE() AND ") +
        "LOWER(TABLE_NAME) = LOWER({0}) AND COLUMN_NAME = {1}", table, column);

    private static bool Required(AppDbContext db, string table, string column) => Any(db,
        "SELECT COUNT(*) AS Value FROM INFORMATION_SCHEMA.COLUMNS WHERE " + (db.Database.IsSqlServer() ? "" : "TABLE_SCHEMA = DATABASE() AND ") +
        "LOWER(TABLE_NAME) = LOWER({0}) AND COLUMN_NAME = {1} AND IS_NULLABLE = 'NO'", table, column);

    // ------------------------------------------------------------ tables, foreign keys, indexes

    /// <summary>Foreign key {table}.PartnerId -> Partner, where it is missing.</summary>
    private static void PartnerKey(AppDbContext db, string table)
    {
        var sql = db.Database.IsSqlServer();
        var exists = sql
            ? Any(db, "SELECT COUNT(*) AS Value FROM sys.foreign_key_columns k JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id WHERE k.parent_object_id = OBJECT_ID({0}) AND c.name = 'PartnerId'", "dbo." + table)
            : Any(db, "SELECT COUNT(*) AS Value FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA = DATABASE() AND LOWER(TABLE_NAME) = LOWER({0}) AND COLUMN_NAME = 'PartnerId' AND REFERENCED_TABLE_NAME IS NOT NULL", table);
        if (exists) return;
        Exec(db, $"ALTER TABLE {table} ADD CONSTRAINT FK_{table}_Partner_PartnerId FOREIGN KEY (PartnerId) REFERENCES Partner (Id)");
        if (sql) Exec(db, $"CREATE INDEX IX_{table}_PartnerId ON {table} (PartnerId)");   // MySQL creates its own
    }

    private static void MySqlTables(AppDbContext db)
    {
        Exec(db, @"CREATE TABLE IF NOT EXISTS `CustomerPlotMapping` (
  `Id` int NOT NULL AUTO_INCREMENT, `LayoutId` int NOT NULL, `CustomerId` int NOT NULL, `MappingDate` date NOT NULL,
  `Remarks` varchar(500) NULL, `CreatedBy` varchar(100) NULL, `CreatedOn` datetime(6) NULL,
  PRIMARY KEY (`Id`), KEY `IX_CustomerPlotMapping_LayoutId` (`LayoutId`), KEY `IX_CustomerPlotMapping_CustomerId` (`CustomerId`),
  CONSTRAINT `FK_CustomerPlotMapping_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `PropertyLayout` (`Id`),
  CONSTRAINT `FK_CustomerPlotMapping_Customer_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `Customer` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        Exec(db, @"CREATE TABLE IF NOT EXISTS `Enquiry` (
  `Id` int NOT NULL AUTO_INCREMENT, `CreatedOn` datetime(6) NOT NULL, `Name` varchar(150) NOT NULL, `Mobile` varchar(20) NOT NULL, `Email` varchar(150) NULL,
  `LayoutId` int NULL, `LayoutName` varchar(150) NULL, `PlotId` int NULL, `PlotLabel` varchar(100) NULL, `Message` varchar(1000) NULL,
  `Status` varchar(20) NOT NULL, `StaffNote` varchar(500) NULL, PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        Exec(db, @"CREATE TABLE IF NOT EXISTS `Partner` (
  `Id` int NOT NULL AUTO_INCREMENT, `Name` varchar(150) NOT NULL, `Mobile` varchar(100) NOT NULL, `Email` varchar(150) NULL,
  `Address` varchar(500) NULL, `Remarks` varchar(500) NULL, `IsActive` tinyint(1) NOT NULL, PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        Exec(db, @"CREATE TABLE IF NOT EXISTS `LayoutPartner` (
  `Id` int NOT NULL AUTO_INCREMENT, `LayoutId` int NOT NULL, `PartnerId` int NOT NULL, `SharePercent` decimal(5,2) NOT NULL,
  PRIMARY KEY (`Id`), UNIQUE KEY `UX_LayoutPartner_Layout_Partner` (`LayoutId`, `PartnerId`), KEY `IX_LayoutPartner_PartnerId` (`PartnerId`),
  CONSTRAINT `FK_LayoutPartner_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `PropertyLayout` (`Id`),
  CONSTRAINT `FK_LayoutPartner_Partner_PartnerId` FOREIGN KEY (`PartnerId`) REFERENCES `Partner` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        Exec(db, @"CREATE TABLE IF NOT EXISTS `MappingFile` (
  `Id` int NOT NULL AUTO_INCREMENT, `MappingId` int NOT NULL, `FileName` varchar(200) NOT NULL, `StoredPath` varchar(200) NOT NULL,
  `SizeBytes` bigint NOT NULL, `UploadedBy` varchar(100) NULL, `UploadedOn` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`), KEY `IX_MappingFile_MappingId` (`MappingId`),
  CONSTRAINT `FK_MappingFile_CustomerPlotMapping_MappingId` FOREIGN KEY (`MappingId`) REFERENCES `CustomerPlotMapping` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        Exec(db, @"CREATE TABLE IF NOT EXISTS `LandFile` (
  `Id` int NOT NULL AUTO_INCREMENT, `LayoutId` int NOT NULL, `FileName` varchar(200) NOT NULL, `StoredPath` varchar(200) NOT NULL,
  `SizeBytes` bigint NOT NULL, `UploadedBy` varchar(100) NULL, `UploadedOn` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`), KEY `IX_LandFile_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_LandFile_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `PropertyLayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        Exec(db, @"CREATE TABLE IF NOT EXISTS `PlotInstallment` (
  `Id` int NOT NULL AUTO_INCREMENT, `PlotSaleId` int NOT NULL, `DueDate` date NOT NULL, `Amount` decimal(18,2) NOT NULL, `Remarks` varchar(200) NULL,
  PRIMARY KEY (`Id`), KEY `IX_PlotInstallment_PlotSaleId` (`PlotSaleId`),
  CONSTRAINT `FK_PlotInstallment_PlotSale_PlotSaleId` FOREIGN KEY (`PlotSaleId`) REFERENCES `PlotSale` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        Exec(db, @"CREATE TABLE IF NOT EXISTS `CompanyInfo` (
  `Id` int NOT NULL, `Name` varchar(150) NOT NULL, `ContactPerson` varchar(150) NULL, `Phone` varchar(50) NULL, `Phone2` varchar(50) NULL, `WhatsApp` varchar(50) NULL,
  `Email` varchar(150) NULL, `Website` varchar(150) NULL, `Address` varchar(500) NULL, `MapLocation` varchar(200) NULL, `About` varchar(2000) NULL,
  `GstNo` varchar(20) NULL, `PanNo` varchar(20) NULL, `BankName` varchar(150) NULL, `BankBranch` varchar(150) NULL, `AccountName` varchar(150) NULL,
  `AccountNo` varchar(30) NULL, `Ifsc` varchar(20) NULL, `UpiId` varchar(100) NULL, `PrintBank` tinyint(1) NOT NULL, `UpdatedBy` varchar(100) NULL, `UpdatedOn` datetime(6) NULL,
  PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");

        const string index ="SELECT COUNT(*) AS Value FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND LOWER(TABLE_NAME) = 'plotsale' AND INDEX_NAME = {0}";
        if (!Any(db, index, "UX_PlotSale_ActivePlotId"))
            Exec(db, "CREATE UNIQUE INDEX `UX_PlotSale_ActivePlotId` ON `PlotSale` (`ActivePlotId`)");
        if (!Any(db, "SELECT COUNT(*) AS Value FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA = DATABASE() AND LOWER(TABLE_NAME) = 'plotsale' AND COLUMN_NAME = 'MappingId' AND REFERENCED_TABLE_NAME IS NOT NULL"))
            Exec(db, "ALTER TABLE `PlotSale` ADD CONSTRAINT `FK_PlotSale_CustomerPlotMapping_MappingId` FOREIGN KEY (`MappingId`) REFERENCES `CustomerPlotMapping` (`Id`)");

        foreach (var table in new[] { "Customer", "Broker" })
            if (Required(db, table, "LayoutId")) Exec(db, $"ALTER TABLE `{table}` MODIFY COLUMN `LayoutId` int NULL");
        // A commission for all plots of a customer has no single plot.
        foreach (var column in new[] { "PlotSaleId", "PlotId" })
            if (Required(db, "BrokerCommission", column)) Exec(db, $"ALTER TABLE `BrokerCommission` MODIFY COLUMN `{column}` int NULL");
    }

    private static void SqlServerTables(AppDbContext db)
    {
        Exec(db, @"
IF OBJECT_ID(N'dbo.CustomerPlotMapping') IS NULL CREATE TABLE dbo.CustomerPlotMapping (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerPlotMapping PRIMARY KEY, LayoutId INT NOT NULL, CustomerId INT NOT NULL, MappingDate DATE NOT NULL,
    Remarks NVARCHAR(500) NULL, CreatedBy NVARCHAR(100) NULL, CreatedOn DATETIME2 NULL,
    CONSTRAINT FK_CustomerPlotMapping_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id),
    CONSTRAINT FK_CustomerPlotMapping_Customer_CustomerId FOREIGN KEY(CustomerId) REFERENCES dbo.Customer(Id));
IF OBJECT_ID(N'dbo.Enquiry') IS NULL CREATE TABLE dbo.Enquiry (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Enquiry PRIMARY KEY, CreatedOn DATETIME2 NOT NULL, Name NVARCHAR(150) NOT NULL, Mobile NVARCHAR(20) NOT NULL, Email NVARCHAR(150) NULL,
    LayoutId INT NULL, LayoutName NVARCHAR(150) NULL, PlotId INT NULL, PlotLabel NVARCHAR(100) NULL, Message NVARCHAR(1000) NULL,
    Status NVARCHAR(20) NOT NULL, StaffNote NVARCHAR(500) NULL);
IF OBJECT_ID(N'dbo.Partner') IS NULL CREATE TABLE dbo.Partner (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Partner PRIMARY KEY, Name NVARCHAR(150) NOT NULL, Mobile NVARCHAR(100) NOT NULL, Email NVARCHAR(150) NULL,
    Address NVARCHAR(500) NULL, Remarks NVARCHAR(500) NULL, IsActive BIT NOT NULL);
IF OBJECT_ID(N'dbo.LayoutPartner') IS NULL CREATE TABLE dbo.LayoutPartner (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LayoutPartner PRIMARY KEY, LayoutId INT NOT NULL, PartnerId INT NOT NULL, SharePercent DECIMAL(5,2) NOT NULL,
    CONSTRAINT UX_LayoutPartner_Layout_Partner UNIQUE (LayoutId, PartnerId),
    CONSTRAINT FK_LayoutPartner_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id),
    CONSTRAINT FK_LayoutPartner_Partner_PartnerId FOREIGN KEY(PartnerId) REFERENCES dbo.Partner(Id));
IF OBJECT_ID(N'dbo.MappingFile') IS NULL CREATE TABLE dbo.MappingFile (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MappingFile PRIMARY KEY, MappingId INT NOT NULL INDEX IX_MappingFile_MappingId, FileName NVARCHAR(200) NOT NULL, StoredPath NVARCHAR(200) NOT NULL,
    SizeBytes BIGINT NOT NULL, UploadedBy NVARCHAR(100) NULL, UploadedOn DATETIME2 NOT NULL,
    CONSTRAINT FK_MappingFile_CustomerPlotMapping_MappingId FOREIGN KEY(MappingId) REFERENCES dbo.CustomerPlotMapping(Id));
IF OBJECT_ID(N'dbo.LandFile') IS NULL CREATE TABLE dbo.LandFile (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LandFile PRIMARY KEY, LayoutId INT NOT NULL INDEX IX_LandFile_LayoutId, FileName NVARCHAR(200) NOT NULL, StoredPath NVARCHAR(200) NOT NULL,
    SizeBytes BIGINT NOT NULL, UploadedBy NVARCHAR(100) NULL, UploadedOn DATETIME2 NOT NULL,
    CONSTRAINT FK_LandFile_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id));
IF OBJECT_ID(N'dbo.PlotInstallment') IS NULL CREATE TABLE dbo.PlotInstallment (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PlotInstallment PRIMARY KEY, PlotSaleId INT NOT NULL INDEX IX_PlotInstallment_PlotSaleId,
    DueDate DATE NOT NULL, Amount DECIMAL(18,2) NOT NULL, Remarks NVARCHAR(200) NULL,
    CONSTRAINT FK_PlotInstallment_PlotSale_PlotSaleId FOREIGN KEY(PlotSaleId) REFERENCES dbo.PlotSale(Id));
IF OBJECT_ID(N'dbo.CompanyInfo') IS NULL CREATE TABLE dbo.CompanyInfo (
    Id INT NOT NULL CONSTRAINT PK_CompanyInfo PRIMARY KEY, Name NVARCHAR(150) NOT NULL, ContactPerson NVARCHAR(150) NULL, Phone NVARCHAR(50) NULL, Phone2 NVARCHAR(50) NULL, WhatsApp NVARCHAR(50) NULL,
    Email NVARCHAR(150) NULL, Website NVARCHAR(150) NULL, Address NVARCHAR(500) NULL, MapLocation NVARCHAR(200) NULL, About NVARCHAR(2000) NULL,
    GstNo NVARCHAR(20) NULL, PanNo NVARCHAR(20) NULL, BankName NVARCHAR(150) NULL, BankBranch NVARCHAR(150) NULL, AccountName NVARCHAR(150) NULL,
    AccountNo NVARCHAR(30) NULL, Ifsc NVARCHAR(20) NULL, UpiId NVARCHAR(100) NULL, PrintBank BIT NOT NULL, UpdatedBy NVARCHAR(100) NULL, UpdatedOn DATETIME2 NULL);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_PlotSale_ActivePlotId'AND object_id=OBJECT_ID('dbo.PlotSale'))
    CREATE UNIQUE INDEX UX_PlotSale_ActivePlotId ON dbo.PlotSale(ActivePlotId) WHERE ActivePlotId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_PlotSale_CustomerPlotMapping_MappingId')
    ALTER TABLE dbo.PlotSale ADD CONSTRAINT FK_PlotSale_CustomerPlotMapping_MappingId FOREIGN KEY(MappingId) REFERENCES dbo.CustomerPlotMapping(Id);");

        foreach (var table in new[] { "Customer", "Broker" }) MakeOptional(db, table, "LayoutId");

        // A commission for all plots of a customer has no single plot.
        foreach (var (column, parent) in new[] { ("PlotSaleId", "PlotSale"), ("PlotId", "Plot") })
        {
            MakeOptional(db, "BrokerCommission", column);
            Exec(db, $@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_key_columns k JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
               WHERE k.parent_object_id = OBJECT_ID('dbo.BrokerCommission') AND c.name = '{column}')
    ALTER TABLE dbo.BrokerCommission ADD CONSTRAINT FK_BrokerCommission_{parent}_{column} FOREIGN KEY({column}) REFERENCES dbo.{parent}(Id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_BrokerCommission_{column}' AND object_id = OBJECT_ID('dbo.BrokerCommission'))
    CREATE INDEX IX_BrokerCommission_{column} ON dbo.BrokerCommission({column});");
        }
    }

    /// <summary>Makes an INT column nullable. SQL Server needs the keys, defaults and indexes on it dropped first.</summary>
    private static void MakeOptional(AppDbContext db, string table, string column)
    {
        if (!Required(db, table, column)) return;
        Exec(db, $@"
DECLARE @s NVARCHAR(MAX) = N'';
SELECT @s += N'ALTER TABLE dbo.{table} DROP CONSTRAINT ' + QUOTENAME(f.name) + N';' FROM sys.foreign_keys f
    JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
    WHERE f.parent_object_id = OBJECT_ID('dbo.{table}') AND c.name = '{column}';
SELECT @s += N'ALTER TABLE dbo.{table} DROP CONSTRAINT ' + QUOTENAME(d.name) + N';' FROM sys.default_constraints d
    JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id
    WHERE d.parent_object_id = OBJECT_ID('dbo.{table}') AND c.name = '{column}';
SELECT @s += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON dbo.{table};' FROM sys.indexes i
    JOIN sys.index_columns k ON k.object_id = i.object_id AND k.index_id = i.index_id JOIN sys.columns c ON c.object_id = k.object_id AND c.column_id = k.column_id
    WHERE i.object_id = OBJECT_ID('dbo.{table}') AND c.name = '{column}' AND i.is_primary_key = 0;
EXEC (@s);
ALTER TABLE dbo.{table} ALTER COLUMN {column} INT NULL;");
    }

    // ------------------------------------------------------------ data

    private static void MoveOldSales(AppDbContext db)
    {
        using var tx = db.Database.BeginTransaction();
        var moved = db.PlotSales.Where(s => s.MappingId == null).OrderBy(s => s.Id).ToList();

        // Plots that were only assigned on the old Customer form, without a sale. The selling rate still has to be entered.
        if (ColumnExists(db, "Customer", "PlotId"))
        {
            var assigned = db.Database.SqlQueryRaw<OldAssignment>("SELECT c.Id AS CustomerId, p.Id AS PlotId, p.LayoutId AS LayoutId FROM Customer c JOIN Plot p ON p.Id = c.PlotId").AsEnumerable().ToList();
            foreach (var a in assigned)
            {
                if (db.PlotSales.Any(s => s.PlotId == a.PlotId && (s.CustomerId == a.CustomerId || s.Status != SalesLedger.Cancelled))) continue;
                var sale = new PlotSale { LayoutId = a.LayoutId, CustomerId = a.CustomerId, PlotId = a.PlotId, Remarks = "Moved from Customer Master - enter the selling rate" };
                db.PlotSales.Add(sale);
                moved.Add(sale);
            }
            if (assigned.Count > 0) Exec(db, "UPDATE Customer SET PlotId = NULL WHERE PlotId IS NOT NULL");
        }
        if (moved.Count == 0) { tx.Commit(); return; }

        var taken = new HashSet<int>();
        foreach (var s in moved)
        {
            s.CalculationType = PlotSale.FixedAmount;
            if (s.Status != SalesLedger.Cancelled && taken.Add(s.PlotId)) s.ActivePlotId = s.PlotId;
        }
        foreach (var g in moved.GroupBy(s => new { s.LayoutId, s.CustomerId, s.SaleDate }))
        {
            var remarks = string.Join("; ", g.Select(s => s.Remarks).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct());
            db.CustomerPlotMappings.Add(new CustomerPlotMapping
            {
                LayoutId = g.Key.LayoutId, CustomerId = g.Key.CustomerId, MappingDate = g.Key.SaleDate, CreatedOn = DateTime.Now,
                Remarks = remarks.Length == 0 ? null : remarks.Length > 500 ? remarks[..500] : remarks, Sales = g.ToList()
            });
        }

        // Receipts saved without a plot: link them when the customer has exactly one plot in that layout.
        foreach (var t in db.CustomerTransactions.Where(t => t.PlotId == null).ToList())
        {
            var own = moved.Where(s => s.CustomerId == t.CustomerId && s.LayoutId == t.LayoutId && s.ActivePlotId != null).ToList();
            if (own.Count == 1) t.PlotId = own[0].PlotId;
        }
        db.SaveChanges();

        // Reserved / Advance / Booked become In Progress or Sold. Sales already marked Sold are left as they were.
        SalesLedger.RefreshPlotsAsync(db, moved.Where(s => s.ActivePlotId != null && s.Status != SalesLedger.Sold).Select(s => s.PlotId)).GetAwaiter().GetResult();
        tx.Commit();
        db.ChangeTracker.Clear();
    }
}

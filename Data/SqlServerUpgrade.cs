using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>
/// Idempotent in-place upgrade for SQL Server databases created by an earlier version of the app
/// (users table, customer audit columns, multi-layout, brokers, commissions, Layout -> child foreign keys).
/// Safe to run on every start. Not used for MySQL, where EnsureCreated builds the current schema.
/// </summary>
public static class SqlServerUpgrade
{
    // Every layout-owned table: LayoutId is a foreign key to the Layout Master (PropertyLayout).
    public static readonly string[] LayoutTables =
        { "Plot", "Customer", "PlotSale", "CustomerTransaction", "OwnerPayment", "Expense", "FinancePerson", "FinanceTransaction", "Broker", "BrokerCommission", "BrokerCommissionPayment" };

    public static void Run(AppDbContext db)
    {
        PlanColumns.EnsureSqlServer(db);
        db.Database.ExecuteSqlRaw(@"
IF OBJECT_ID(N'dbo.AppUser') IS NULL
    CREATE TABLE dbo.AppUser (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AppUser PRIMARY KEY,
        UserName NVARCHAR(100) NOT NULL,
        FullName NVARCHAR(150) NULL,
        PasswordHash NVARCHAR(500) NOT NULL,
        Role NVARCHAR(100) NOT NULL,
        IsActive BIT NOT NULL,
        CreatedOn DATETIME2 NOT NULL);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_AppUser_UserName')
    CREATE UNIQUE INDEX UX_AppUser_UserName ON dbo.AppUser(UserName);
IF OBJECT_ID(N'dbo.Customer') IS NOT NULL AND COL_LENGTH('dbo.Customer', 'CreatedBy') IS NULL
    ALTER TABLE dbo.Customer ADD CreatedBy NVARCHAR(100) NULL;
IF OBJECT_ID(N'dbo.Customer') IS NOT NULL AND COL_LENGTH('dbo.Customer', 'CreatedOn') IS NULL
    ALTER TABLE dbo.Customer ADD CreatedOn DATETIME2 NULL;");
        db.Database.ExecuteSqlRaw(@"
IF OBJECT_ID(N'dbo.Customer') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Customer_PlotId')
    CREATE UNIQUE INDEX UX_Customer_PlotId ON dbo.Customer(PlotId) WHERE PlotId IS NOT NULL;");

        // Multi-layout, broker portal and commission ledger.
        db.Database.ExecuteSqlRaw(@"
IF OBJECT_ID(N'dbo.Broker') IS NULL CREATE TABLE dbo.Broker (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, Name NVARCHAR(150) NOT NULL, Mobile NVARCHAR(100) NULL, Email NVARCHAR(150) NULL, Address NVARCHAR(500) NULL, AppUserId INT NULL, IsActive BIT NOT NULL CONSTRAINT DF_Broker_IsActive DEFAULT(1), CONSTRAINT FK_Broker_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_Broker_User FOREIGN KEY(AppUserId) REFERENCES dbo.AppUser(Id));
IF OBJECT_ID(N'dbo.BrokerCommission') IS NULL CREATE TABLE dbo.BrokerCommission (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, PlotSaleId INT NOT NULL, PlotId INT NOT NULL, CustomerId INT NOT NULL, BrokerId INT NOT NULL, CommissionType NVARCHAR(20) NOT NULL, Rate DECIMAL(18,2) NOT NULL, CommissionAmount DECIMAL(18,2) NOT NULL, PaidAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_BrokerCommission_Paid DEFAULT(0), Remarks NVARCHAR(500) NULL, CONSTRAINT FK_BC_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_BC_Sale FOREIGN KEY(PlotSaleId) REFERENCES dbo.PlotSale(Id), CONSTRAINT FK_BC_Plot FOREIGN KEY(PlotId) REFERENCES dbo.Plot(Id), CONSTRAINT FK_BC_Customer FOREIGN KEY(CustomerId) REFERENCES dbo.Customer(Id), CONSTRAINT FK_BC_Broker FOREIGN KEY(BrokerId) REFERENCES dbo.Broker(Id));
IF OBJECT_ID(N'dbo.BrokerCommissionPayment') IS NULL CREATE TABLE dbo.BrokerCommissionPayment (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, BrokerCommissionId INT NOT NULL, Date DATE NOT NULL, Amount DECIMAL(18,2) NOT NULL, PaymentMode NVARCHAR(100) NULL, Reference NVARCHAR(100) NULL, Remarks NVARCHAR(500) NULL, CONSTRAINT FK_BCP_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_BCP_Commission FOREIGN KEY(BrokerCommissionId) REFERENCES dbo.BrokerCommission(Id));
");
        foreach (var table in new[] { "Plot", "Customer", "PlotSale", "CustomerTransaction", "OwnerPayment", "Expense", "FinancePerson", "FinanceTransaction" })
            db.Database.ExecuteSqlRaw($"IF COL_LENGTH('dbo.{table}','LayoutId') IS NULL ALTER TABLE dbo.{table} ADD LayoutId INT NOT NULL CONSTRAINT DF_{table}_LayoutId DEFAULT(1);");
        db.Database.ExecuteSqlRaw(@"IF COL_LENGTH('dbo.Customer','BrokerId') IS NULL ALTER TABLE dbo.Customer ADD BrokerId INT NULL;
IF COL_LENGTH('dbo.PropertyLayout','IsActive') IS NULL ALTER TABLE dbo.PropertyLayout ADD IsActive BIT NOT NULL CONSTRAINT DF_PropertyLayout_IsActive DEFAULT(1);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_Broker_AppUserId' AND object_id=OBJECT_ID('dbo.Broker')) CREATE UNIQUE INDEX UX_Broker_AppUserId ON dbo.Broker(AppUserId) WHERE AppUserId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_Customer_BrokerId') ALTER TABLE dbo.Customer ADD CONSTRAINT FK_Customer_BrokerId FOREIGN KEY(BrokerId) REFERENCES dbo.Broker(Id);");
        db.Database.ExecuteSqlRaw(@"IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Plot_PlotCode' AND object_id=OBJECT_ID('dbo.Plot')) DROP INDEX IX_Plot_PlotCode ON dbo.Plot;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_Plot_Layout_PlotCode' AND object_id=OBJECT_ID('dbo.Plot')) CREATE UNIQUE INDEX UX_Plot_Layout_PlotCode ON dbo.Plot(LayoutId, PlotCode);
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_FinancePerson_PersonName' AND object_id=OBJECT_ID('dbo.FinancePerson')) DROP INDEX IX_FinancePerson_PersonName ON dbo.FinancePerson;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_FinancePerson_Layout_PersonName' AND object_id=OBJECT_ID('dbo.FinancePerson')) CREATE UNIQUE INDEX UX_FinancePerson_Layout_PersonName ON dbo.FinancePerson(LayoutId, PersonName);");

        // Layout Master (parent) -> layout-owned tables (children): add the foreign key where none exists yet.
        foreach (var table in LayoutTables)
            db.Database.ExecuteSqlRaw($@"
IF NOT EXISTS (SELECT 1 FROM sys.foreign_key_columns fkc JOIN sys.columns c ON c.object_id = fkc.parent_object_id AND c.column_id = fkc.parent_column_id
               WHERE fkc.parent_object_id = OBJECT_ID('dbo.{table}') AND c.name = 'LayoutId')
    ALTER TABLE dbo.{table} WITH NOCHECK ADD CONSTRAINT FK_{table}_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);");
    }
}

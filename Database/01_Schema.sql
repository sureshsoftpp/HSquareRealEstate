-- H Square Real Estate – SQL Server schema (matches the EF Core model).
-- Use this when appsettings 'Database:AutoCreate' is false.

IF DB_ID(N'HSquareDb') IS NULL CREATE DATABASE HSquareDb;
GO
USE HSquareDb;
GO

CREATE TABLE dbo.PropertyLayout (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PropertyLayout PRIMARY KEY,
    Name NVARCHAR(150) NOT NULL,
    Location NVARCHAR(150) NULL,
    OwnerName NVARCHAR(150) NULL,
    OwnerContact NVARCHAR(100) NULL,
    TotalLandArea DECIMAL(18,2) NULL,
    LandPurchaseCost DECIMAL(18,2) NOT NULL,
    OtherCosts DECIMAL(18,2) NOT NULL,
    AgreementValue DECIMAL(18,2) NOT NULL,
    AgreementDate DATE NULL,
    AgreementEndDate DATE NULL,
    Status NVARCHAR(100) NULL,
    Remarks NVARCHAR(500) NULL
);
GO

CREATE TABLE dbo.FinancePerson (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_FinancePerson PRIMARY KEY,
    PersonName NVARCHAR(150) NOT NULL,
    ExtraAmountAgreed DECIMAL(18,2) NOT NULL,
    Remarks NVARCHAR(500) NULL
);
GO
CREATE UNIQUE INDEX IX_FinancePerson_PersonName ON dbo.FinancePerson(PersonName);
GO

CREATE TABLE dbo.FinanceTransaction (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_FinanceTransaction PRIMARY KEY,
    Date DATE NOT NULL,
    FundingSource NVARCHAR(100) NULL,
    FinancePersonId INT NOT NULL,
    AmountReceived DECIMAL(18,2) NOT NULL,
    AmountReturned DECIMAL(18,2) NOT NULL,
    TransactionType NVARCHAR(100) NULL,
    PaymentMode NVARCHAR(100) NULL,
    Remarks NVARCHAR(500) NULL,
    CONSTRAINT FK_FinanceTransaction_FinancePersonId FOREIGN KEY (FinancePersonId) REFERENCES dbo.FinancePerson(Id)
);
GO
CREATE INDEX IX_FinanceTransaction_FinancePersonId ON dbo.FinanceTransaction(FinancePersonId);
GO

CREATE TABLE dbo.OwnerPayment (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OwnerPayment PRIMARY KEY,
    Date DATE NOT NULL,
    PaymentType NVARCHAR(100) NULL,
    PaymentMode NVARCHAR(100) NULL,
    ReferenceUtr NVARCHAR(100) NULL,
    Amount DECIMAL(18,2) NOT NULL,
    PaidTo NVARCHAR(150) NULL,
    PaidBy NVARCHAR(150) NULL,
    Remarks NVARCHAR(500) NULL
);
GO

CREATE TABLE dbo.Plot (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Plot PRIMARY KEY,
    PlotCode NVARCHAR(100) NOT NULL,
    PlotNo NVARCHAR(100) NULL,
    Block NVARCHAR(100) NULL,
    PlotType NVARCHAR(100) NULL,
    AreaSqFt DECIMAL(18,2) NOT NULL,
    Facing NVARCHAR(100) NULL,
    RoadWidthFt DECIMAL(18,2) NULL,
    RatePerSqFt DECIMAL(18,2) NULL,
    Status NVARCHAR(100) NULL,
    Notes NVARCHAR(500) NULL
);
GO
CREATE UNIQUE INDEX IX_Plot_PlotCode ON dbo.Plot(PlotCode);
GO

CREATE TABLE dbo.Customer (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customer PRIMARY KEY,
    CustomerCode NVARCHAR(100) NULL,
    PlotId INT NULL,
    Name NVARCHAR(150) NOT NULL,
    Mobile NVARCHAR(100) NULL,
    Address NVARCHAR(500) NULL,
    IdProofType NVARCHAR(100) NULL,
    IdProof NVARCHAR(100) NULL,
    LeadSource NVARCHAR(100) NULL,
    Notes NVARCHAR(500) NULL,
    CreatedBy NVARCHAR(100) NULL,
    CreatedOn DATETIME2 NULL,
    CONSTRAINT FK_Customer_PlotId FOREIGN KEY (PlotId) REFERENCES dbo.Plot(Id)
);
GO
CREATE UNIQUE INDEX UX_Customer_PlotId ON dbo.Customer(PlotId) WHERE PlotId IS NOT NULL;
GO

CREATE TABLE dbo.PlotSale (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PlotSale PRIMARY KEY,
    PlotId INT NOT NULL,
    CustomerId INT NOT NULL,
    SaleDate DATE NOT NULL,
    NegotiatedPrice DECIMAL(18,2) NOT NULL,
    Status NVARCHAR(100) NULL,
    Remarks NVARCHAR(500) NULL,
    CONSTRAINT FK_PlotSale_PlotId FOREIGN KEY (PlotId) REFERENCES dbo.Plot(Id),
    CONSTRAINT FK_PlotSale_CustomerId FOREIGN KEY (CustomerId) REFERENCES dbo.Customer(Id)
);
GO
CREATE INDEX IX_PlotSale_PlotId ON dbo.PlotSale(PlotId);
GO
CREATE INDEX IX_PlotSale_CustomerId ON dbo.PlotSale(CustomerId);
GO

CREATE TABLE dbo.CustomerTransaction (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_CustomerTransaction PRIMARY KEY,
    ReceiptCode NVARCHAR(100) NULL,
    Date DATE NOT NULL,
    CustomerId INT NOT NULL,
    PlotId INT NULL,
    TransactionType NVARCHAR(100) NULL,
    PaymentMode NVARCHAR(100) NULL,
    ReferenceUtr NVARCHAR(100) NULL,
    Amount DECIMAL(18,2) NOT NULL,
    ReceivedBy NVARCHAR(150) NULL,
    Remarks NVARCHAR(500) NULL,
    CONSTRAINT FK_CustomerTransaction_CustomerId FOREIGN KEY (CustomerId) REFERENCES dbo.Customer(Id),
    CONSTRAINT FK_CustomerTransaction_PlotId FOREIGN KEY (PlotId) REFERENCES dbo.Plot(Id)
);
GO
CREATE INDEX IX_CustomerTransaction_CustomerId ON dbo.CustomerTransaction(CustomerId);
GO
CREATE INDEX IX_CustomerTransaction_PlotId ON dbo.CustomerTransaction(PlotId);
GO

CREATE TABLE dbo.Expense (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Expense PRIMARY KEY,
    ExpenseCode NVARCHAR(100) NULL,
    Date DATE NOT NULL,
    LayoutName NVARCHAR(150) NULL,
    Description NVARCHAR(500) NULL,
    Category NVARCHAR(100) NULL,
    Vendor NVARCHAR(150) NULL,
    PaymentMode NVARCHAR(100) NULL,
    ReferenceBillNo NVARCHAR(100) NULL,
    Amount DECIMAL(18,2) NOT NULL,
    PaidBy NVARCHAR(150) NULL,
    Remarks NVARCHAR(500) NULL
);
GO

CREATE TABLE dbo.AppUser (
    Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AppUser PRIMARY KEY,
    UserName NVARCHAR(100) NOT NULL,
    FullName NVARCHAR(150) NULL,
    PasswordHash NVARCHAR(500) NOT NULL,
    Role NVARCHAR(100) NOT NULL,
    IsActive BIT NOT NULL,
    CreatedOn DATETIME2 NOT NULL
);
GO
CREATE UNIQUE INDEX UX_AppUser_UserName ON dbo.AppUser(UserName);
GO
-- The default admin user is created by the application on first start (password is hashed by the app).

-- Dashboard summary (same metrics as the workbook's Dashboard sheet)
CREATE VIEW dbo.vw_Dashboard AS
SELECT
  (SELECT COUNT(*) FROM dbo.Plot) AS TotalPlots,
  (SELECT COUNT(*) FROM dbo.Plot WHERE Status = 'Available') AS AvailablePlots,
  (SELECT COUNT(*) FROM dbo.Plot WHERE Status = 'Booked') AS BookedPlots,
  (SELECT COUNT(*) FROM dbo.Plot WHERE Status = 'Sold') AS SoldPlots,
  (SELECT ISNULL(SUM(NegotiatedPrice),0) FROM dbo.PlotSale WHERE Status <> 'Cancelled') AS TotalPlotSaleValue,
  (SELECT ISNULL(SUM(Amount),0) FROM dbo.CustomerTransaction) AS CustomerCollections,
  (SELECT ISNULL(SUM(Amount),0) FROM dbo.OwnerPayment) AS OwnerPayments,
  (SELECT ISNULL(SUM(Amount),0) FROM dbo.Expense) AS TotalExpenses;
GO

-- Multi-layout and broker portal upgrade (also safe for an existing HSquareDb).
IF COL_LENGTH('dbo.PropertyLayout','IsActive') IS NULL ALTER TABLE dbo.PropertyLayout ADD IsActive BIT NOT NULL CONSTRAINT DF_PropertyLayout_IsActive DEFAULT(1);
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Plot_PlotCode' AND object_id=OBJECT_ID('dbo.Plot')) DROP INDEX IX_Plot_PlotCode ON dbo.Plot;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_Plot_Layout_PlotCode' AND object_id=OBJECT_ID('dbo.Plot')) CREATE UNIQUE INDEX UX_Plot_Layout_PlotCode ON dbo.Plot(LayoutId, PlotCode);
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_FinancePerson_PersonName' AND object_id=OBJECT_ID('dbo.FinancePerson')) DROP INDEX IX_FinancePerson_PersonName ON dbo.FinancePerson;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_FinancePerson_Layout_PersonName' AND object_id=OBJECT_ID('dbo.FinancePerson')) CREATE UNIQUE INDEX UX_FinancePerson_Layout_PersonName ON dbo.FinancePerson(LayoutId, PersonName);
IF COL_LENGTH('dbo.Plot','LayoutId') IS NULL ALTER TABLE dbo.Plot ADD LayoutId INT NOT NULL CONSTRAINT DF_Plot_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.Customer','LayoutId') IS NULL ALTER TABLE dbo.Customer ADD LayoutId INT NOT NULL CONSTRAINT DF_Customer_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.Customer','BrokerId') IS NULL ALTER TABLE dbo.Customer ADD BrokerId INT NULL;
IF COL_LENGTH('dbo.PlotSale','LayoutId') IS NULL ALTER TABLE dbo.PlotSale ADD LayoutId INT NOT NULL CONSTRAINT DF_PlotSale_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.CustomerTransaction','LayoutId') IS NULL ALTER TABLE dbo.CustomerTransaction ADD LayoutId INT NOT NULL CONSTRAINT DF_CustomerTransaction_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.OwnerPayment','LayoutId') IS NULL ALTER TABLE dbo.OwnerPayment ADD LayoutId INT NOT NULL CONSTRAINT DF_OwnerPayment_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.Expense','LayoutId') IS NULL ALTER TABLE dbo.Expense ADD LayoutId INT NOT NULL CONSTRAINT DF_Expense_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.FinancePerson','LayoutId') IS NULL ALTER TABLE dbo.FinancePerson ADD LayoutId INT NOT NULL CONSTRAINT DF_FinancePerson_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.FinanceTransaction','LayoutId') IS NULL ALTER TABLE dbo.FinanceTransaction ADD LayoutId INT NOT NULL CONSTRAINT DF_FinanceTransaction_LayoutId DEFAULT(1);
GO
IF OBJECT_ID(N'dbo.Broker') IS NULL CREATE TABLE dbo.Broker (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, Name NVARCHAR(150) NOT NULL, Mobile NVARCHAR(100) NULL, Email NVARCHAR(150) NULL, Address NVARCHAR(500) NULL, AppUserId INT NULL, IsActive BIT NOT NULL CONSTRAINT DF_Broker_IsActive DEFAULT(1), CONSTRAINT FK_Broker_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_Broker_User FOREIGN KEY(AppUserId) REFERENCES dbo.AppUser(Id));
IF OBJECT_ID(N'dbo.BrokerCommission') IS NULL CREATE TABLE dbo.BrokerCommission (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, PlotSaleId INT NOT NULL, PlotId INT NOT NULL, CustomerId INT NOT NULL, BrokerId INT NOT NULL, CommissionType NVARCHAR(20) NOT NULL, Rate DECIMAL(18,2) NOT NULL, CommissionAmount DECIMAL(18,2) NOT NULL, PaidAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_BrokerCommission_Paid DEFAULT(0), Remarks NVARCHAR(500) NULL, CONSTRAINT FK_BC_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_BC_Sale FOREIGN KEY(PlotSaleId) REFERENCES dbo.PlotSale(Id), CONSTRAINT FK_BC_Plot FOREIGN KEY(PlotId) REFERENCES dbo.Plot(Id), CONSTRAINT FK_BC_Customer FOREIGN KEY(CustomerId) REFERENCES dbo.Customer(Id), CONSTRAINT FK_BC_Broker FOREIGN KEY(BrokerId) REFERENCES dbo.Broker(Id));
IF OBJECT_ID(N'dbo.BrokerCommissionPayment') IS NULL CREATE TABLE dbo.BrokerCommissionPayment (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, BrokerCommissionId INT NOT NULL, Date DATE NOT NULL, Amount DECIMAL(18,2) NOT NULL, PaymentMode NVARCHAR(100) NULL, Reference NVARCHAR(100) NULL, Remarks NVARCHAR(500) NULL, CONSTRAINT FK_BCP_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_BCP_Commission FOREIGN KEY(BrokerCommissionId) REFERENCES dbo.BrokerCommission(Id));
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_Broker_AppUserId' AND object_id=OBJECT_ID('dbo.Broker')) CREATE UNIQUE INDEX UX_Broker_AppUserId ON dbo.Broker(AppUserId) WHERE AppUserId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_Customer_BrokerId') ALTER TABLE dbo.Customer ADD CONSTRAINT FK_Customer_BrokerId FOREIGN KEY(BrokerId) REFERENCES dbo.Broker(Id);
GO

-- Layout Master (parent) -> layout-owned tables (children).
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_Plot_PropertyLayout_LayoutId') ALTER TABLE dbo.Plot ADD CONSTRAINT FK_Plot_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_Customer_PropertyLayout_LayoutId') ALTER TABLE dbo.Customer ADD CONSTRAINT FK_Customer_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_PlotSale_PropertyLayout_LayoutId') ALTER TABLE dbo.PlotSale ADD CONSTRAINT FK_PlotSale_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_CustomerTransaction_PropertyLayout_LayoutId') ALTER TABLE dbo.CustomerTransaction ADD CONSTRAINT FK_CustomerTransaction_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_OwnerPayment_PropertyLayout_LayoutId') ALTER TABLE dbo.OwnerPayment ADD CONSTRAINT FK_OwnerPayment_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_Expense_PropertyLayout_LayoutId') ALTER TABLE dbo.Expense ADD CONSTRAINT FK_Expense_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_FinancePerson_PropertyLayout_LayoutId') ALTER TABLE dbo.FinancePerson ADD CONSTRAINT FK_FinancePerson_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_FinanceTransaction_PropertyLayout_LayoutId') ALTER TABLE dbo.FinanceTransaction ADD CONSTRAINT FK_FinanceTransaction_PropertyLayout_LayoutId FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id);
GO

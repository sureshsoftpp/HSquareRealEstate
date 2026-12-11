-- Run against an existing HSquareDb. Back up the database first.
USE HSquareDb;
GO
IF COL_LENGTH('dbo.Plot','LayoutId') IS NULL ALTER TABLE dbo.Plot ADD LayoutId INT NOT NULL CONSTRAINT DF_Plot_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.Customer','LayoutId') IS NULL ALTER TABLE dbo.Customer ADD LayoutId INT NOT NULL CONSTRAINT DF_Customer_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.PlotSale','LayoutId') IS NULL ALTER TABLE dbo.PlotSale ADD LayoutId INT NOT NULL CONSTRAINT DF_PlotSale_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.CustomerTransaction','LayoutId') IS NULL ALTER TABLE dbo.CustomerTransaction ADD LayoutId INT NOT NULL CONSTRAINT DF_CustomerTransaction_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.OwnerPayment','LayoutId') IS NULL ALTER TABLE dbo.OwnerPayment ADD LayoutId INT NOT NULL CONSTRAINT DF_OwnerPayment_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.Expense','LayoutId') IS NULL ALTER TABLE dbo.Expense ADD LayoutId INT NOT NULL CONSTRAINT DF_Expense_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.FinancePerson','LayoutId') IS NULL ALTER TABLE dbo.FinancePerson ADD LayoutId INT NOT NULL CONSTRAINT DF_FinancePerson_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.FinanceTransaction','LayoutId') IS NULL ALTER TABLE dbo.FinanceTransaction ADD LayoutId INT NOT NULL CONSTRAINT DF_FinanceTransaction_LayoutId DEFAULT(1);
IF COL_LENGTH('dbo.Customer','BrokerId') IS NULL ALTER TABLE dbo.Customer ADD BrokerId INT NULL;
IF COL_LENGTH('dbo.PropertyLayout','IsActive') IS NULL ALTER TABLE dbo.PropertyLayout ADD IsActive BIT NOT NULL CONSTRAINT DF_PropertyLayout_IsActive DEFAULT(1);
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_Plot_PlotCode' AND object_id=OBJECT_ID('dbo.Plot')) DROP INDEX IX_Plot_PlotCode ON dbo.Plot;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_Plot_Layout_PlotCode' AND object_id=OBJECT_ID('dbo.Plot')) CREATE UNIQUE INDEX UX_Plot_Layout_PlotCode ON dbo.Plot(LayoutId, PlotCode);
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_FinancePerson_PersonName' AND object_id=OBJECT_ID('dbo.FinancePerson')) DROP INDEX IX_FinancePerson_PersonName ON dbo.FinancePerson;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_FinancePerson_Layout_PersonName' AND object_id=OBJECT_ID('dbo.FinancePerson')) CREATE UNIQUE INDEX UX_FinancePerson_Layout_PersonName ON dbo.FinancePerson(LayoutId, PersonName);
GO
IF OBJECT_ID(N'dbo.Broker') IS NULL CREATE TABLE dbo.Broker (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, Name NVARCHAR(150) NOT NULL, Mobile NVARCHAR(100) NULL, Email NVARCHAR(150) NULL, Address NVARCHAR(500) NULL, AppUserId INT NULL, IsActive BIT NOT NULL CONSTRAINT DF_Broker_IsActive DEFAULT(1), CONSTRAINT FK_Broker_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_Broker_User FOREIGN KEY(AppUserId) REFERENCES dbo.AppUser(Id));
IF OBJECT_ID(N'dbo.BrokerCommission') IS NULL CREATE TABLE dbo.BrokerCommission (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, PlotSaleId INT NOT NULL, PlotId INT NOT NULL, CustomerId INT NOT NULL, BrokerId INT NOT NULL, CommissionType NVARCHAR(20) NOT NULL, Rate DECIMAL(18,2) NOT NULL, CommissionAmount DECIMAL(18,2) NOT NULL, PaidAmount DECIMAL(18,2) NOT NULL CONSTRAINT DF_BrokerCommission_Paid DEFAULT(0), Remarks NVARCHAR(500) NULL, CONSTRAINT FK_BC_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_BC_Sale FOREIGN KEY(PlotSaleId) REFERENCES dbo.PlotSale(Id), CONSTRAINT FK_BC_Plot FOREIGN KEY(PlotId) REFERENCES dbo.Plot(Id), CONSTRAINT FK_BC_Customer FOREIGN KEY(CustomerId) REFERENCES dbo.Customer(Id), CONSTRAINT FK_BC_Broker FOREIGN KEY(BrokerId) REFERENCES dbo.Broker(Id));
IF OBJECT_ID(N'dbo.BrokerCommissionPayment') IS NULL CREATE TABLE dbo.BrokerCommissionPayment (Id INT IDENTITY PRIMARY KEY, LayoutId INT NOT NULL, BrokerCommissionId INT NOT NULL, Date DATE NOT NULL, Amount DECIMAL(18,2) NOT NULL, PaymentMode NVARCHAR(100) NULL, Reference NVARCHAR(100) NULL, Remarks NVARCHAR(500) NULL, CONSTRAINT FK_BCP_Layout FOREIGN KEY(LayoutId) REFERENCES dbo.PropertyLayout(Id), CONSTRAINT FK_BCP_Commission FOREIGN KEY(BrokerCommissionId) REFERENCES dbo.BrokerCommission(Id));
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_Broker_AppUserId' AND object_id=OBJECT_ID('dbo.Broker')) CREATE UNIQUE INDEX UX_Broker_AppUserId ON dbo.Broker(AppUserId) WHERE AppUserId IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name='FK_Customer_BrokerId') ALTER TABLE dbo.Customer ADD CONSTRAINT FK_Customer_BrokerId FOREIGN KEY(BrokerId) REFERENCES dbo.Broker(Id);
GO

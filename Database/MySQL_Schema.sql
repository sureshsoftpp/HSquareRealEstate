-- H Square Real Estate – MySQL / MariaDB schema (phpMyAdmin). Matches the EF Core model.
-- Normally not needed: with Database:Provider=MySql and Database:AutoCreate=true the app creates these tables itself.
-- To use: create/select the database (e.g. hsquare) in phpMyAdmin, then Import this file.


/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!40101 SET NAMES utf8mb4 */;
/*!40103 SET @OLD_TIME_ZONE=@@TIME_ZONE */;
/*!40103 SET TIME_ZONE='+00:00' */;
/*!40014 SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0 */;
/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;
/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;
/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `appuser` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `UserName` varchar(100) NOT NULL,
  `FullName` varchar(150) DEFAULT NULL,
  `PasswordHash` varchar(500) NOT NULL,
  `Role` varchar(100) NOT NULL,
  `IsActive` tinyint(1) NOT NULL,
  `CreatedOn` datetime(6) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_AppUser_UserName` (`UserName`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `broker` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `Name` varchar(150) NOT NULL,
  `Mobile` varchar(100) DEFAULT NULL,
  `Email` varchar(150) DEFAULT NULL,
  `Address` varchar(500) DEFAULT NULL,
  `AppUserId` int(11) DEFAULT NULL,
  `IsActive` tinyint(1) NOT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_Broker_AppUserId` (`AppUserId`),
  KEY `IX_Broker_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_Broker_AppUser_AppUserId` FOREIGN KEY (`AppUserId`) REFERENCES `appuser` (`Id`),
  CONSTRAINT `FK_Broker_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `brokercommission` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `PlotSaleId` int(11) NOT NULL,
  `PlotId` int(11) NOT NULL,
  `CustomerId` int(11) NOT NULL,
  `BrokerId` int(11) NOT NULL,
  `CommissionType` varchar(20) NOT NULL,
  `Rate` decimal(18,2) NOT NULL,
  `CommissionAmount` decimal(18,2) NOT NULL,
  `PaidAmount` decimal(18,2) NOT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_BrokerCommission_BrokerId` (`BrokerId`),
  KEY `IX_BrokerCommission_CustomerId` (`CustomerId`),
  KEY `IX_BrokerCommission_PlotId` (`PlotId`),
  KEY `IX_BrokerCommission_PlotSaleId` (`PlotSaleId`),
  KEY `FK_BrokerCommission_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_BrokerCommission_Broker_BrokerId` FOREIGN KEY (`BrokerId`) REFERENCES `broker` (`Id`),
  CONSTRAINT `FK_BrokerCommission_Customer_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `customer` (`Id`),
  CONSTRAINT `FK_BrokerCommission_PlotSale_PlotSaleId` FOREIGN KEY (`PlotSaleId`) REFERENCES `plotsale` (`Id`),
  CONSTRAINT `FK_BrokerCommission_Plot_PlotId` FOREIGN KEY (`PlotId`) REFERENCES `plot` (`Id`),
  CONSTRAINT `FK_BrokerCommission_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `brokercommissionpayment` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `BrokerCommissionId` int(11) NOT NULL,
  `Date` date NOT NULL,
  `Amount` decimal(18,2) NOT NULL,
  `PaymentMode` varchar(100) DEFAULT NULL,
  `Reference` varchar(100) DEFAULT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_BrokerCommissionPayment_BrokerCommissionId` (`BrokerCommissionId`),
  KEY `FK_BrokerCommissionPayment_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_BrokerCommissionPayment_BrokerCommission_BrokerCommissionId` FOREIGN KEY (`BrokerCommissionId`) REFERENCES `brokercommission` (`Id`),
  CONSTRAINT `FK_BrokerCommissionPayment_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `customer` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `CustomerCode` varchar(100) DEFAULT NULL,
  `PlotId` int(11) DEFAULT NULL,
  `BrokerId` int(11) DEFAULT NULL,
  `Name` varchar(150) NOT NULL,
  `Mobile` varchar(100) DEFAULT NULL,
  `Address` varchar(500) DEFAULT NULL,
  `IdProofType` varchar(100) DEFAULT NULL,
  `IdProof` varchar(100) DEFAULT NULL,
  `LeadSource` varchar(100) DEFAULT NULL,
  `Notes` varchar(500) DEFAULT NULL,
  `CreatedBy` varchar(100) DEFAULT NULL,
  `CreatedOn` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_Customer_PlotId` (`PlotId`),
  KEY `IX_Customer_BrokerId` (`BrokerId`),
  KEY `FK_Customer_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_Customer_BrokerId` FOREIGN KEY (`BrokerId`) REFERENCES `broker` (`Id`),
  CONSTRAINT `FK_Customer_Plot_PlotId` FOREIGN KEY (`PlotId`) REFERENCES `plot` (`Id`),
  CONSTRAINT `FK_Customer_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `customertransaction` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `ReceiptCode` varchar(100) DEFAULT NULL,
  `Date` date NOT NULL,
  `CustomerId` int(11) NOT NULL,
  `PlotId` int(11) DEFAULT NULL,
  `TransactionType` varchar(100) DEFAULT NULL,
  `PaymentMode` varchar(100) DEFAULT NULL,
  `ReferenceUtr` varchar(100) DEFAULT NULL,
  `Amount` decimal(18,2) NOT NULL,
  `ReceivedBy` varchar(150) DEFAULT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_CustomerTransaction_CustomerId` (`CustomerId`),
  KEY `IX_CustomerTransaction_PlotId` (`PlotId`),
  KEY `FK_CustomerTransaction_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_CustomerTransaction_Customer_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `customer` (`Id`),
  CONSTRAINT `FK_CustomerTransaction_Plot_PlotId` FOREIGN KEY (`PlotId`) REFERENCES `plot` (`Id`),
  CONSTRAINT `FK_CustomerTransaction_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `expense` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `ExpenseCode` varchar(100) DEFAULT NULL,
  `Date` date NOT NULL,
  `LayoutName` varchar(150) DEFAULT NULL,
  `Description` varchar(500) DEFAULT NULL,
  `Category` varchar(100) DEFAULT NULL,
  `Vendor` varchar(150) DEFAULT NULL,
  `PaymentMode` varchar(100) DEFAULT NULL,
  `ReferenceBillNo` varchar(100) DEFAULT NULL,
  `Amount` decimal(18,2) NOT NULL,
  `PaidBy` varchar(150) DEFAULT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `FK_Expense_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_Expense_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `financeperson` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `PersonName` varchar(150) NOT NULL,
  `ExtraAmountAgreed` decimal(18,2) NOT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_FinancePerson_Layout_PersonName` (`LayoutId`,`PersonName`),
  CONSTRAINT `FK_FinancePerson_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `financetransaction` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `Date` date NOT NULL,
  `FundingSource` varchar(100) DEFAULT NULL,
  `FinancePersonId` int(11) NOT NULL,
  `AmountReceived` decimal(18,2) NOT NULL,
  `AmountReturned` decimal(18,2) NOT NULL,
  `TransactionType` varchar(100) DEFAULT NULL,
  `PaymentMode` varchar(100) DEFAULT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_FinanceTransaction_FinancePersonId` (`FinancePersonId`),
  KEY `FK_FinanceTransaction_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_FinanceTransaction_FinancePerson_FinancePersonId` FOREIGN KEY (`FinancePersonId`) REFERENCES `financeperson` (`Id`),
  CONSTRAINT `FK_FinanceTransaction_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `ownerpayment` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `Date` date NOT NULL,
  `PaymentType` varchar(100) DEFAULT NULL,
  `PaymentMode` varchar(100) DEFAULT NULL,
  `ReferenceUtr` varchar(100) DEFAULT NULL,
  `Amount` decimal(18,2) NOT NULL,
  `PaidTo` varchar(150) DEFAULT NULL,
  `PaidBy` varchar(150) DEFAULT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `FK_OwnerPayment_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_OwnerPayment_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `plot` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `PlotCode` varchar(100) NOT NULL,
  `PlotNo` varchar(100) DEFAULT NULL,
  `Block` varchar(100) DEFAULT NULL,
  `PlotType` varchar(100) DEFAULT NULL,
  `AreaSqFt` decimal(18,2) NOT NULL,
  `Facing` varchar(100) DEFAULT NULL,
  `RoadWidthFt` decimal(18,2) DEFAULT NULL,
  `RatePerSqFt` decimal(18,2) DEFAULT NULL,
  `Status` varchar(100) DEFAULT NULL,
  `Notes` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  UNIQUE KEY `UX_Plot_Layout_PlotCode` (`LayoutId`,`PlotCode`),
  CONSTRAINT `FK_Plot_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `plotsale` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `LayoutId` int(11) NOT NULL,
  `PlotId` int(11) NOT NULL,
  `CustomerId` int(11) NOT NULL,
  `SaleDate` date NOT NULL,
  `NegotiatedPrice` decimal(18,2) NOT NULL,
  `Status` varchar(100) DEFAULT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_PlotSale_CustomerId` (`CustomerId`),
  KEY `IX_PlotSale_PlotId` (`PlotId`),
  KEY `FK_PlotSale_PropertyLayout_LayoutId` (`LayoutId`),
  CONSTRAINT `FK_PlotSale_Customer_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `customer` (`Id`),
  CONSTRAINT `FK_PlotSale_Plot_PlotId` FOREIGN KEY (`PlotId`) REFERENCES `plot` (`Id`),
  CONSTRAINT `FK_PlotSale_PropertyLayout_LayoutId` FOREIGN KEY (`LayoutId`) REFERENCES `propertylayout` (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8 */;
CREATE TABLE `propertylayout` (
  `Id` int(11) NOT NULL AUTO_INCREMENT,
  `IsActive` tinyint(1) NOT NULL,
  `Name` varchar(150) NOT NULL,
  `Location` varchar(150) DEFAULT NULL,
  `OwnerName` varchar(150) DEFAULT NULL,
  `OwnerContact` varchar(100) DEFAULT NULL,
  `TotalLandArea` decimal(18,2) DEFAULT NULL,
  `LandPurchaseCost` decimal(18,2) NOT NULL,
  `OtherCosts` decimal(18,2) NOT NULL,
  `AgreementValue` decimal(18,2) NOT NULL,
  `AgreementDate` date DEFAULT NULL,
  `AgreementEndDate` date DEFAULT NULL,
  `Status` varchar(100) DEFAULT NULL,
  `Remarks` varchar(500) DEFAULT NULL,
  PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_general_ci;
/*!40101 SET character_set_client = @saved_cs_client */;
/*!40103 SET TIME_ZONE=@OLD_TIME_ZONE */;

/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;
/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;
/*!40014 SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS */;
/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
/*!40111 SET SQL_NOTES=@OLD_SQL_NOTES */;


-- Fresh start: deletes every bill, product, customer, supplier and salesman in NewPOS.
-- Keeps Users (logins) and Units. Take a backup first. Close the POS before running.
USE NewPOS;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DELETE FROM dbo.SalesReturnLines;
DELETE FROM dbo.SalesReturns;
DELETE FROM dbo.SalesInvoiceLines;
DELETE FROM dbo.SalesInvoices;
DELETE FROM dbo.PurchaseReturnLines;
DELETE FROM dbo.PurchaseReturns;
DELETE FROM dbo.PurchaseLines;
DELETE FROM dbo.Purchases;
DELETE FROM dbo.StockAdjustmentLines;
DELETE FROM dbo.StockAdjustments;
DELETE FROM dbo.Receipts;
DELETE FROM dbo.SupplierPayments;
DELETE FROM dbo.Promises;
DELETE FROM dbo.CashEntries;
DELETE FROM dbo.Tokens;
IF OBJECT_ID('dbo.HeldBills') IS NOT NULL DELETE FROM dbo.HeldBills;
DELETE FROM dbo.ProductRolls;
DELETE FROM dbo.Products;
DELETE FROM dbo.Customers;
DELETE FROM dbo.Suppliers;
DELETE FROM dbo.Salesmen;

-- Numbering starts again from 1 (only tables with an identity column).
DECLARE @t sysname, @sql nvarchar(400);
DECLARE c CURSOR LOCAL FOR
    SELECT name FROM sys.tables
    WHERE OBJECTPROPERTY(object_id, 'TableHasIdentity') = 1 AND name NOT IN ('Users');
OPEN c;
FETCH NEXT FROM c INTO @t;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @sql = N'DBCC CHECKIDENT (' + QUOTENAME(@t, '''') + N', RESEED, 0) WITH NO_INFOMSGS;';
    EXEC (@sql);
    FETCH NEXT FROM c INTO @t;
END
CLOSE c; DEALLOCATE c;

-- The sales screen needs one salesman.
INSERT INTO dbo.Salesmen (SmCode, Name) VALUES (1, N'Counter');

COMMIT;

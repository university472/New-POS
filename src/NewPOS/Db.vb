Imports System.Data
Imports Microsoft.Data.SqlClient

''' <summary>All SQL Server access: schema creation, seed data, lookups and invoice saving.</summary>
Public Module Db

    Public Property DatabaseName As String = ""
    Public Property EngineName As String = ""

#Region "Helpers"

    Public Function Open() As SqlConnection
        Dim cn As New SqlConnection(Settings.ConnectionString)
        cn.Open()
        Return cn
    End Function

    ''' <summary>Creates a parameter; Nothing becomes DBNull.</summary>
    Public Function P(name As String, value As Object) As SqlParameter
        Return New SqlParameter(name, If(value, DBNull.Value))
    End Function

    Private Function MakeCmd(cn As SqlConnection, tx As SqlTransaction, sql As String, ps As SqlParameter()) As SqlCommand
        Dim cmd As New SqlCommand(sql, cn, tx)
        If ps IsNot Nothing AndAlso ps.Length > 0 Then cmd.Parameters.AddRange(ps)
        Return cmd
    End Function

    Public Function Scalar(sql As String, ParamArray ps As SqlParameter()) As Object
        Using cn = Open()
            Using cmd = MakeCmd(cn, Nothing, sql, ps)
                Dim v = cmd.ExecuteScalar()
                Return If(v Is DBNull.Value, Nothing, v)
            End Using
        End Using
    End Function

    Public Function Exec(sql As String, ParamArray ps As SqlParameter()) As Integer
        Using cn = Open()
            Using cmd = MakeCmd(cn, Nothing, sql, ps)
                Return cmd.ExecuteNonQuery()
            End Using
        End Using
    End Function

    Public Function Table(sql As String, ParamArray ps As SqlParameter()) As DataTable
        Dim dt As New DataTable()
        Using cn = Open()
            Using cmd = MakeCmd(cn, Nothing, sql, ps)
                Using rd = cmd.ExecuteReader()
                    dt.Load(rd)
                End Using
            End Using
        End Using
        Return dt
    End Function

    Private Function Str(r As DataRow, col As String) As String
        Return If(r.IsNull(col), "", CStr(r(col)))
    End Function

#End Region

#Region "Schema"

    Public Sub EnsureDatabase()
        Dim csb As New SqlConnectionStringBuilder(Settings.ConnectionString)
        If String.IsNullOrWhiteSpace(csb.InitialCatalog) Then
            csb.InitialCatalog = "NewPOS"
            Settings.ConnectionString = csb.ConnectionString
        End If
        DatabaseName = csb.InitialCatalog

        Dim master As New SqlConnectionStringBuilder(csb.ConnectionString) With {.InitialCatalog = "master"}
        Using cn As New SqlConnection(master.ConnectionString)
            cn.Open()
            EngineName = FriendlyVersion(cn.ServerVersion)
            Const createDb = "DECLARE @s NVARCHAR(400) = N'CREATE DATABASE ' + QUOTENAME(@db); " &
                             "IF DB_ID(@db) IS NULL EXEC(@s);"
            Using cmd As New SqlCommand(createDb, cn)
                cmd.Parameters.AddWithValue("@db", DatabaseName)
                cmd.ExecuteNonQuery()
            End Using
        End Using

        Using cn = Open()
            For Each sql In SchemaScripts
                Using cmd As New SqlCommand(sql, cn)
                    cmd.ExecuteNonQuery()
                End Using
            Next
        End Using

        Seed()
    End Sub

    Private Function FriendlyVersion(v As String) As String
        Dim parts = v.Split("."c)
        Dim major, minor As Integer
        Integer.TryParse(parts(0), major)
        If parts.Length > 1 Then Integer.TryParse(parts(1), minor)
        Select Case major
            Case 17 : Return "SQL Server 2025"
            Case 16 : Return "SQL Server 2022"
            Case 15 : Return "SQL Server 2019"
            Case 14 : Return "SQL Server 2017"
            Case 13 : Return "SQL Server 2016"
            Case 12 : Return "SQL Server 2014"
            Case 11 : Return "SQL Server 2012"
            Case 10 : Return If(minor >= 50, "SQL Server 2008 R2", "SQL Server 2008")
            Case Else : Return "SQL Server " & v
        End Select
    End Function

    Private ReadOnly SchemaScripts As String() = {
"IF OBJECT_ID('dbo.Users') IS NULL
CREATE TABLE dbo.Users (
    UserId       INT IDENTITY(1,1) PRIMARY KEY,
    UserName     NVARCHAR(50)  NOT NULL UNIQUE,
    FullName     NVARCHAR(100) NOT NULL,
    PasswordHash NVARCHAR(200) NOT NULL,
    IsActive     BIT NOT NULL DEFAULT 1
);",
"IF OBJECT_ID('dbo.Units') IS NULL
CREATE TABLE dbo.Units (
    UnitName  NVARCHAR(20) NOT NULL PRIMARY KEY,
    SortOrder INT NOT NULL DEFAULT 0
);",
"IF OBJECT_ID('dbo.Salesmen') IS NULL
CREATE TABLE dbo.Salesmen (
    SmCode   INT NOT NULL PRIMARY KEY,
    Name     NVARCHAR(100) NOT NULL,
    Phone    NVARCHAR(30) NULL,
    IsActive BIT NOT NULL DEFAULT 1
);",
"IF OBJECT_ID('dbo.Customers') IS NULL
CREATE TABLE dbo.Customers (
    AccountId      INT IDENTITY(1,1) PRIMARY KEY,
    Title          NVARCHAR(150) NOT NULL UNIQUE,
    Phone          NVARCHAR(30) NULL,
    Address        NVARCHAR(250) NULL,
    OpeningBalance DECIMAL(18,2) NOT NULL DEFAULT 0
);",
"IF OBJECT_ID('dbo.Products') IS NULL
CREATE TABLE dbo.Products (
    ProductId   INT IDENTITY(1,1) PRIMARY KEY,
    Code        NVARCHAR(30)  NOT NULL UNIQUE,
    Barcode     NVARCHAR(50)  NULL,
    Description NVARCHAR(200) NOT NULL,
    Unit        NVARCHAR(20)  NOT NULL DEFAULT 'PCS' REFERENCES dbo.Units(UnitName),
    ThanMtr     DECIMAL(18,3) NOT NULL DEFAULT 1,
    Rate        DECIMAL(18,2) NOT NULL DEFAULT 0,
    StockQty    DECIMAL(18,3) NOT NULL DEFAULT 0,
    IsActive    BIT NOT NULL DEFAULT 1
);",
"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Products_Barcode')
CREATE INDEX IX_Products_Barcode ON dbo.Products(Barcode);",
"IF OBJECT_ID('dbo.SalesInvoices') IS NULL
CREATE TABLE dbo.SalesInvoices (
    InvoiceNo    INT NOT NULL PRIMARY KEY,
    InvoiceDate  DATE NOT NULL,
    SaleType     NVARCHAR(10) NOT NULL,
    AccountId    INT NULL REFERENCES dbo.Customers(AccountId),
    AccountTitle NVARCHAR(150) NULL,
    RefNo        NVARCHAR(50) NULL,
    SmCode       INT NULL REFERENCES dbo.Salesmen(SmCode),
    Remarks      NVARCHAR(500) NULL,
    TotalPks     DECIMAL(18,3) NOT NULL,
    TotalQty     DECIMAL(18,3) NOT NULL,
    GrossTotal   DECIMAL(18,2) NOT NULL,
    Discount     DECIMAL(18,2) NOT NULL,
    Expenses     DECIMAL(18,2) NOT NULL,
    Payable      DECIMAL(18,2) NOT NULL,
    CreatedBy    NVARCHAR(50) NOT NULL,
    CreatedAt    DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF OBJECT_ID('dbo.SalesInvoiceLines') IS NULL
CREATE TABLE dbo.SalesInvoiceLines (
    LineId      INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceNo   INT NOT NULL REFERENCES dbo.SalesInvoices(InvoiceNo),
    LineNum     INT NOT NULL,
    ProductId   INT NULL REFERENCES dbo.Products(ProductId),
    Code        NVARCHAR(30) NULL,
    Description NVARCHAR(200) NOT NULL,
    Unit        NVARCHAR(20) NOT NULL,
    Pks         DECIMAL(18,3) NOT NULL,
    QtyPerPack  DECIMAL(18,3) NOT NULL,
    Qty         DECIMAL(18,3) NOT NULL,
    Rate        DECIMAL(18,2) NOT NULL,
    DiscPct     DECIMAL(9,2)  NOT NULL,
    Value       DECIMAL(18,2) NOT NULL
);",
"IF OBJECT_ID('dbo.SalesReturns') IS NULL
CREATE TABLE dbo.SalesReturns (
    ReturnNo      INT NOT NULL PRIMARY KEY,
    ReturnDate    DATE NOT NULL,
    SaleType      NVARCHAR(10) NOT NULL,
    AccountId     INT NULL REFERENCES dbo.Customers(AccountId),
    AccountTitle  NVARCHAR(150) NULL,
    OrigInvoiceNo INT NULL REFERENCES dbo.SalesInvoices(InvoiceNo),
    SmCode        INT NULL REFERENCES dbo.Salesmen(SmCode),
    Remarks       NVARCHAR(500) NULL,
    TotalPks      DECIMAL(18,3) NOT NULL,
    TotalQty      DECIMAL(18,3) NOT NULL,
    GrossTotal    DECIMAL(18,2) NOT NULL,
    Discount      DECIMAL(18,2) NOT NULL,
    Expenses      DECIMAL(18,2) NOT NULL,
    Payable       DECIMAL(18,2) NOT NULL,
    CreatedBy     NVARCHAR(50) NOT NULL,
    CreatedAt     DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF OBJECT_ID('dbo.SalesReturnLines') IS NULL
CREATE TABLE dbo.SalesReturnLines (
    LineId      INT IDENTITY(1,1) PRIMARY KEY,
    ReturnNo    INT NOT NULL REFERENCES dbo.SalesReturns(ReturnNo),
    LineNum     INT NOT NULL,
    ProductId   INT NULL REFERENCES dbo.Products(ProductId),
    Code        NVARCHAR(30) NULL,
    Description NVARCHAR(200) NOT NULL,
    Unit        NVARCHAR(20) NOT NULL,
    Pks         DECIMAL(18,3) NOT NULL,
    QtyPerPack  DECIMAL(18,3) NOT NULL,
    Qty         DECIMAL(18,3) NOT NULL,
    Rate        DECIMAL(18,2) NOT NULL,
    DiscPct     DECIMAL(9,2)  NOT NULL,
    Value       DECIMAL(18,2) NOT NULL
);",
"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SalesReturns_OrigInvoice')
CREATE INDEX IX_SalesReturns_OrigInvoice ON dbo.SalesReturns(OrigInvoiceNo);",
"IF COL_LENGTH('dbo.Products', 'CostPrice') IS NULL
ALTER TABLE dbo.Products ADD CostPrice DECIMAL(18,2) NOT NULL CONSTRAINT DF_Products_CostPrice DEFAULT 0;",
"IF OBJECT_ID('dbo.Suppliers') IS NULL
CREATE TABLE dbo.Suppliers (
    SupplierId     INT IDENTITY(1,1) PRIMARY KEY,
    Title          NVARCHAR(150) NOT NULL UNIQUE,
    Phone          NVARCHAR(30) NULL,
    Address        NVARCHAR(250) NULL,
    OpeningBalance DECIMAL(18,2) NOT NULL DEFAULT 0
);",
"IF OBJECT_ID('dbo.Purchases') IS NULL
CREATE TABLE dbo.Purchases (
    PurchaseNo    INT NOT NULL PRIMARY KEY,
    PurchaseDate  DATE NOT NULL,
    PurchaseType  NVARCHAR(10) NOT NULL,
    SupplierId    INT NULL REFERENCES dbo.Suppliers(SupplierId),
    SupplierTitle NVARCHAR(150) NULL,
    BillNo        NVARCHAR(50) NULL,
    Remarks       NVARCHAR(500) NULL,
    TotalPks      DECIMAL(18,3) NOT NULL,
    TotalQty      DECIMAL(18,3) NOT NULL,
    GrossTotal    DECIMAL(18,2) NOT NULL,
    Discount      DECIMAL(18,2) NOT NULL,
    Expenses      DECIMAL(18,2) NOT NULL,
    Payable       DECIMAL(18,2) NOT NULL,
    CreatedBy     NVARCHAR(50) NOT NULL,
    CreatedAt     DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF OBJECT_ID('dbo.PurchaseLines') IS NULL
CREATE TABLE dbo.PurchaseLines (
    LineId      INT IDENTITY(1,1) PRIMARY KEY,
    PurchaseNo  INT NOT NULL REFERENCES dbo.Purchases(PurchaseNo),
    LineNum     INT NOT NULL,
    ProductId   INT NULL REFERENCES dbo.Products(ProductId),
    Code        NVARCHAR(30) NULL,
    Description NVARCHAR(200) NOT NULL,
    Unit        NVARCHAR(20) NOT NULL,
    Pks         DECIMAL(18,3) NOT NULL,
    QtyPerPack  DECIMAL(18,3) NOT NULL,
    Qty         DECIMAL(18,3) NOT NULL,
    Rate        DECIMAL(18,2) NOT NULL,
    DiscPct     DECIMAL(9,2)  NOT NULL,
    Value       DECIMAL(18,2) NOT NULL,
    UnitCost    DECIMAL(18,4) NOT NULL
);",
"IF COL_LENGTH('dbo.PurchaseLines', 'SaleRate') IS NULL
ALTER TABLE dbo.PurchaseLines ADD SaleRate DECIMAL(18,2) NULL;",
"IF OBJECT_ID('dbo.PurchaseReturns') IS NULL
CREATE TABLE dbo.PurchaseReturns (
    PReturnNo      INT NOT NULL PRIMARY KEY,
    ReturnDate     DATE NOT NULL,
    ReturnType     NVARCHAR(10) NOT NULL,
    SupplierId     INT NULL REFERENCES dbo.Suppliers(SupplierId),
    SupplierTitle  NVARCHAR(150) NULL,
    OrigPurchaseNo INT NULL REFERENCES dbo.Purchases(PurchaseNo),
    Remarks        NVARCHAR(500) NULL,
    TotalPks       DECIMAL(18,3) NOT NULL,
    TotalQty       DECIMAL(18,3) NOT NULL,
    GrossTotal     DECIMAL(18,2) NOT NULL,
    Discount       DECIMAL(18,2) NOT NULL,
    Expenses       DECIMAL(18,2) NOT NULL,
    Payable        DECIMAL(18,2) NOT NULL,
    CreatedBy      NVARCHAR(50) NOT NULL,
    CreatedAt      DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF OBJECT_ID('dbo.PurchaseReturnLines') IS NULL
CREATE TABLE dbo.PurchaseReturnLines (
    LineId      INT IDENTITY(1,1) PRIMARY KEY,
    PReturnNo   INT NOT NULL REFERENCES dbo.PurchaseReturns(PReturnNo),
    LineNum     INT NOT NULL,
    ProductId   INT NULL REFERENCES dbo.Products(ProductId),
    Code        NVARCHAR(30) NULL,
    Description NVARCHAR(200) NOT NULL,
    Unit        NVARCHAR(20) NOT NULL,
    Pks         DECIMAL(18,3) NOT NULL,
    QtyPerPack  DECIMAL(18,3) NOT NULL,
    Qty         DECIMAL(18,3) NOT NULL,
    Rate        DECIMAL(18,2) NOT NULL,
    DiscPct     DECIMAL(9,2)  NOT NULL,
    Value       DECIMAL(18,2) NOT NULL
);",
"IF OBJECT_ID('dbo.SupplierPayments') IS NULL
CREATE TABLE dbo.SupplierPayments (
    PaymentNo   INT NOT NULL PRIMARY KEY,
    PaymentDate DATE NOT NULL,
    SupplierId  INT NOT NULL REFERENCES dbo.Suppliers(SupplierId),
    Amount      DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
    Mode        NVARCHAR(20) NOT NULL,
    RefNo       NVARCHAR(50) NULL,
    Remarks     NVARCHAR(500) NULL,
    CreatedBy   NVARCHAR(50) NOT NULL,
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF COL_LENGTH('dbo.Salesmen', 'CommissionPct') IS NULL
ALTER TABLE dbo.Salesmen ADD CommissionPct DECIMAL(5,2) NOT NULL CONSTRAINT DF_Salesmen_CommissionPct DEFAULT 0;",
"UPDATE dbo.Products SET Barcode = NULL WHERE Barcode IS NOT NULL AND LTRIM(RTRIM(Barcode)) = '';",
"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Products_Barcode')
   AND NOT EXISTS (SELECT Barcode FROM dbo.Products WHERE Barcode IS NOT NULL GROUP BY Barcode HAVING COUNT(*) > 1)
CREATE UNIQUE INDEX UX_Products_Barcode ON dbo.Products(Barcode) WHERE Barcode IS NOT NULL;",
"IF OBJECT_ID('dbo.StockAdjustments') IS NULL
CREATE TABLE dbo.StockAdjustments (
    AdjNo     INT NOT NULL PRIMARY KEY,
    AdjDate   DATE NOT NULL,
    Remarks   NVARCHAR(500) NULL,
    CreatedBy NVARCHAR(50) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF OBJECT_ID('dbo.StockAdjustmentLines') IS NULL
CREATE TABLE dbo.StockAdjustmentLines (
    LineId      INT IDENTITY(1,1) PRIMARY KEY,
    AdjNo       INT NOT NULL REFERENCES dbo.StockAdjustments(AdjNo),
    LineNum     INT NOT NULL,
    ProductId   INT NOT NULL REFERENCES dbo.Products(ProductId),
    Code        NVARCHAR(30) NULL,
    Description NVARCHAR(200) NOT NULL,
    Unit        NVARCHAR(20) NOT NULL,
    StockBefore DECIMAL(18,3) NOT NULL,
    QtyChange   DECIMAL(18,3) NOT NULL CHECK (QtyChange <> 0),
    StockAfter  DECIMAL(18,3) NOT NULL,
    Reason      NVARCHAR(60) NOT NULL,
    CostPrice   DECIMAL(18,2) NOT NULL
);",
"IF OBJECT_ID('dbo.Tokens') IS NULL
CREATE TABLE dbo.Tokens (
    TokenId      INT IDENTITY(1,1) PRIMARY KEY,
    TokenDate    DATE NOT NULL,
    TokenNo      INT NOT NULL,
    CustomerName NVARCHAR(150) NULL,
    Phone        NVARCHAR(30) NULL,
    InvoiceNo    INT NULL,
    ReadyBy      DATE NULL,
    Notes        NVARCHAR(500) NULL,
    Status       NVARCHAR(10) NOT NULL DEFAULT 'ISSUED',
    DeliveredAt  DATETIME2 NULL,
    CreatedBy    NVARCHAR(50) NOT NULL,
    CreatedAt    DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT UQ_Tokens_DateNo UNIQUE (TokenDate, TokenNo)
);",
"IF OBJECT_ID('dbo.Promises') IS NULL
CREATE TABLE dbo.Promises (
    PromiseNo   INT NOT NULL PRIMARY KEY,
    PromiseDate DATE NOT NULL,
    AccountId   INT NOT NULL REFERENCES dbo.Customers(AccountId),
    Amount      DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
    DueDate     DATE NOT NULL,
    Remarks     NVARCHAR(500) NULL,
    Status      NVARCHAR(10) NOT NULL DEFAULT 'OPEN',
    ClosedAt    DATETIME2 NULL,
    CreatedBy   NVARCHAR(50) NOT NULL,
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF OBJECT_ID('dbo.CashEntries') IS NULL
CREATE TABLE dbo.CashEntries (
    EntryNo   INT NOT NULL PRIMARY KEY,
    EntryDate DATE NOT NULL,
    Direction NVARCHAR(3) NOT NULL CHECK (Direction IN ('IN', 'OUT')),
    Head      NVARCHAR(60) NOT NULL,
    Amount    DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
    Remarks   NVARCHAR(500) NULL,
    CreatedBy NVARCHAR(50) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF OBJECT_ID('dbo.Receipts') IS NULL
CREATE TABLE dbo.Receipts (
    ReceiptNo   INT NOT NULL PRIMARY KEY,
    ReceiptDate DATE NOT NULL,
    AccountId   INT NOT NULL REFERENCES dbo.Customers(AccountId),
    Amount      DECIMAL(18,2) NOT NULL CHECK (Amount > 0),
    Mode        NVARCHAR(20) NOT NULL,
    RefNo       NVARCHAR(50) NULL,
    Remarks     NVARCHAR(500) NULL,
    CreatedBy   NVARCHAR(50) NOT NULL,
    CreatedAt   DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF COL_LENGTH('dbo.Products', 'TrackRolls') IS NULL
BEGIN
    ALTER TABLE dbo.Products ADD TrackRolls BIT NOT NULL CONSTRAINT DF_Products_TrackRolls DEFAULT 0;
    -- products already sold by THAN become fabric products
    EXEC('UPDATE dbo.Products SET TrackRolls = 1 WHERE Unit = ''THAN''');
END",
"IF OBJECT_ID('dbo.ProductRolls') IS NULL
CREATE TABLE dbo.ProductRolls (
    RollId    INT IDENTITY(1,1) PRIMARY KEY,
    ProductId INT NOT NULL REFERENCES dbo.Products(ProductId),
    Length    DECIMAL(18,3) NOT NULL,          -- length when it came in
    Remaining DECIMAL(18,3) NOT NULL,          -- length left; 0 = used up
    IsPiece   BIT NOT NULL DEFAULT 0,          -- a cut piece (e.g. returned 3 m), not a full than
    Source    NVARCHAR(20) NOT NULL,           -- PURCHASE, SALE RETURN, OPENING, ADJUSTMENT
    SourceNo  INT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_ProductRolls_Product')
CREATE INDEX IX_ProductRolls_Product ON dbo.ProductRolls(ProductId, Remaining);",
"IF COL_LENGTH('dbo.SalesInvoiceLines', 'Lengths') IS NULL ALTER TABLE dbo.SalesInvoiceLines ADD Lengths NVARCHAR(400) NULL;",
"IF COL_LENGTH('dbo.SalesReturnLines', 'Lengths') IS NULL ALTER TABLE dbo.SalesReturnLines ADD Lengths NVARCHAR(400) NULL;",
"IF COL_LENGTH('dbo.PurchaseLines', 'Lengths') IS NULL ALTER TABLE dbo.PurchaseLines ADD Lengths NVARCHAR(400) NULL;",
"IF COL_LENGTH('dbo.PurchaseReturnLines', 'Lengths') IS NULL ALTER TABLE dbo.PurchaseReturnLines ADD Lengths NVARCHAR(400) NULL;",
"IF COL_LENGTH('dbo.Purchases', 'AddsStock') IS NULL
ALTER TABLE dbo.Purchases ADD AddsStock BIT NOT NULL CONSTRAINT DF_Purchases_AddsStock DEFAULT 1,
                              EditedBy NVARCHAR(50) NULL, EditedAt DATETIME2 NULL;",
"IF COL_LENGTH('dbo.Products', 'OpeningQty') IS NULL ALTER TABLE dbo.Products ADD OpeningQty DECIMAL(18,3) NULL;",
"-- Products from before OpeningQty: stock that never moved is still the opening stock from the Product form.
IF EXISTS (SELECT 1 FROM dbo.Products WHERE OpeningQty IS NULL)
UPDATE p SET OpeningQty = CASE WHEN p.StockQty > 0
        AND NOT EXISTS (SELECT 1 FROM dbo.PurchaseLines x WHERE x.ProductId = p.ProductId)
        AND NOT EXISTS (SELECT 1 FROM dbo.SalesInvoiceLines x WHERE x.ProductId = p.ProductId)
        AND NOT EXISTS (SELECT 1 FROM dbo.SalesReturnLines x WHERE x.ProductId = p.ProductId)
        AND NOT EXISTS (SELECT 1 FROM dbo.PurchaseReturnLines x WHERE x.ProductId = p.ProductId)
        AND NOT EXISTS (SELECT 1 FROM dbo.StockAdjustmentLines x WHERE x.ProductId = p.ProductId)
    THEN p.StockQty ELSE 0 END
FROM dbo.Products p WHERE p.OpeningQty IS NULL;",
"IF OBJECT_ID('dbo.vCashMovements', 'V') IS NOT NULL DROP VIEW dbo.vCashMovements;",
"CREATE VIEW dbo.vCashMovements AS
-- Every movement of cash in the drawer. Credit sales/purchases and non-cash receipts/payments are not cash.
SELECT InvoiceDate AS TxnDate, 1 AS Ord, CAST('CASH SALE' AS NVARCHAR(20)) AS TxnType, InvoiceNo AS DocNo,
       CAST(ISNULL(AccountTitle, '') AS NVARCHAR(300)) AS Details,
       Payable AS CashIn, CAST(0 AS DECIMAL(18,2)) AS CashOut, CreatedAt
  FROM dbo.SalesInvoices WHERE SaleType = 'CASH'
UNION ALL
SELECT r.ReceiptDate, 2, 'RECEIPT', r.ReceiptNo, c.Title + ISNULL(' - ' + r.Remarks, ''), r.Amount, 0, r.CreatedAt
  FROM dbo.Receipts r JOIN dbo.Customers c ON c.AccountId = r.AccountId WHERE r.Mode = 'CASH'
UNION ALL
SELECT ReturnDate, 3, 'SALE RETURN', ReturnNo,
       ISNULL(AccountTitle, '') + ISNULL(' (Inv. ' + CAST(OrigInvoiceNo AS NVARCHAR(20)) + ')', ''), 0, Payable, CreatedAt
  FROM dbo.SalesReturns WHERE SaleType = 'CASH'
UNION ALL
SELECT PurchaseDate, 4, 'CASH PURCHASE', PurchaseNo, ISNULL(SupplierTitle, '') + ISNULL(' / Bill ' + BillNo, ''), 0, Payable, CreatedAt
  FROM dbo.Purchases WHERE PurchaseType = 'CASH'
UNION ALL
SELECT p.PaymentDate, 5, 'SUPPLIER PAYMENT', p.PaymentNo, s.Title + ISNULL(' - ' + p.Remarks, ''), 0, p.Amount, p.CreatedAt
  FROM dbo.SupplierPayments p JOIN dbo.Suppliers s ON s.SupplierId = p.SupplierId WHERE p.Mode = 'CASH'
UNION ALL
SELECT ReturnDate, 8, 'PURCHASE RETURN', PReturnNo,
       ISNULL(SupplierTitle, '') + ISNULL(' (Pur. ' + CAST(OrigPurchaseNo AS NVARCHAR(20)) + ')', ''), Payable, 0, CreatedAt
  FROM dbo.PurchaseReturns WHERE ReturnType = 'CASH'
UNION ALL
SELECT EntryDate, CASE WHEN Direction = 'IN' THEN 6 WHEN Head LIKE 'Transfer%' THEN 9 ELSE 7 END,
       CASE WHEN Direction = 'IN' THEN 'CASH IN' WHEN Head LIKE 'Transfer%' THEN 'CASH TRANSFER' ELSE 'EXPENSE' END,
       EntryNo, Head + ISNULL(' - ' + Remarks, ''),
       CASE WHEN Direction = 'IN' THEN Amount ELSE 0 END, CASE WHEN Direction = 'OUT' THEN Amount ELSE 0 END, CreatedAt
  FROM dbo.CashEntries;",
"IF COL_LENGTH('dbo.SalesInvoices', 'EditedBy') IS NULL
ALTER TABLE dbo.SalesInvoices ADD EditedBy NVARCHAR(50) NULL, EditedAt DATETIME2 NULL;",
"IF COL_LENGTH('dbo.Promises', 'InvoiceNo') IS NULL ALTER TABLE dbo.Promises ADD InvoiceNo INT NULL;",
"IF OBJECT_ID('dbo.HeldBills') IS NULL
CREATE TABLE dbo.HeldBills (
    HoldNo    INT NOT NULL PRIMARY KEY,
    HeldAt    DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    Customer  NVARCHAR(150) NULL,
    Items     INT NOT NULL,
    Amount    DECIMAL(18,2) NOT NULL,
    Data      NVARCHAR(MAX) NOT NULL,   -- the bill as JSON (SalesInvoiceData)
    HeldBy    NVARCHAR(50) NOT NULL
);",
"IF OBJECT_ID('dbo.ShopProfile') IS NULL
CREATE TABLE dbo.ShopProfile (
    Id         INT NOT NULL PRIMARY KEY CHECK (Id = 1),   -- one row
    ShopName   NVARCHAR(150) NOT NULL,
    Address    NVARCHAR(300) NULL,
    Phone      NVARCHAR(150) NULL,
    TopMode    NVARCHAR(10) NOT NULL DEFAULT 'NONE',      -- NONE, LOGO, QR
    TopImage   VARBINARY(MAX) NULL,                       -- PNG
    QrCaption  NVARCHAR(60) NULL,
    ThanksText NVARCHAR(200) NULL,
    UpdatedAt  DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);",
"IF COL_LENGTH('dbo.ShopProfile', 'BarcodeDigits') IS NULL
ALTER TABLE dbo.ShopProfile ADD BarcodeDigits INT NOT NULL CONSTRAINT DF_ShopProfile_BarcodeDigits DEFAULT 6,
                                LabelSize NVARCHAR(30) NULL, LabelPrinter NVARCHAR(200) NULL;",
"-- Admin: only admins open the ADMIN tab (dashboard, profit, users). The first login (admin) is an admin.
IF COL_LENGTH('dbo.Users', 'IsAdmin') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD IsAdmin BIT NOT NULL CONSTRAINT DF_Users_IsAdmin DEFAULT 0;
    EXEC('UPDATE dbo.Users SET IsAdmin = 1 WHERE UserName = ''admin''
          OR UserId = (SELECT MIN(UserId) FROM dbo.Users WHERE NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserName = ''admin''))');
END",
"IF COL_LENGTH('dbo.ShopProfile', 'StockCheck') IS NULL
ALTER TABLE dbo.ShopProfile ADD StockCheck NVARCHAR(10) NOT NULL CONSTRAINT DF_ShopProfile_StockCheck DEFAULT 'ASK';",
"-- Alerts: stock alert level per product; an alert the user closed is not shown again (until the stock is refilled).
IF COL_LENGTH('dbo.Products', 'AlertQty') IS NULL
ALTER TABLE dbo.Products ADD AlertQty DECIMAL(18,3) NULL, AlertSeen BIT NOT NULL CONSTRAINT DF_Products_AlertSeen DEFAULT 0;",
"-- Fabric: alert also by the number of thans left (e.g. 1 than)
IF COL_LENGTH('dbo.Products', 'AlertThans') IS NULL ALTER TABLE dbo.Products ADD AlertThans INT NULL;",
"IF COL_LENGTH('dbo.Promises', 'AlertSeen') IS NULL
ALTER TABLE dbo.Promises ADD AlertSeen BIT NOT NULL CONSTRAINT DF_Promises_AlertSeen DEFAULT 0;",
"-- Profit: the cost price of each item at the time it was sold (bills from before this use the product's cost price).
IF COL_LENGTH('dbo.SalesInvoiceLines', 'UnitCost') IS NULL
BEGIN
    ALTER TABLE dbo.SalesInvoiceLines ADD UnitCost DECIMAL(18,4) NULL;
    EXEC('UPDATE l SET UnitCost = p.CostPrice FROM dbo.SalesInvoiceLines l JOIN dbo.Products p ON p.ProductId = l.ProductId');
END",
"IF COL_LENGTH('dbo.SalesReturnLines', 'UnitCost') IS NULL
BEGIN
    ALTER TABLE dbo.SalesReturnLines ADD UnitCost DECIMAL(18,4) NULL;
    EXEC('UPDATE l SET UnitCost = p.CostPrice FROM dbo.SalesReturnLines l JOIN dbo.Products p ON p.ProductId = l.ProductId');
END"
    }

    ''' <summary>
    ''' Inserts the starting data only into empty tables: the units list, the admin login and one salesman.
    ''' No sample products, customers or suppliers: a new shop starts empty.
    ''' </summary>
    Private Sub Seed()
        If CInt(Scalar("SELECT COUNT(*) FROM dbo.Units")) = 0 Then
            Dim order = 0
            For Each u In {"THAN", "MTR", "GAZ", "PCS", "BOX", "SET", "DOZEN", "SUIT"}
                order += 1
                Exec("INSERT INTO dbo.Units (UnitName, SortOrder) VALUES (@u, @o)", P("@u", u), P("@o", order))
            Next
        End If

        If CInt(Scalar("SELECT COUNT(*) FROM dbo.Users")) = 0 Then
            Exec("INSERT INTO dbo.Users (UserName, FullName, PasswordHash, IsAdmin) VALUES (@u, @f, @h, 1)",
                 P("@u", "admin"), P("@f", "Administrator"), P("@h", PasswordHasher.Hash("admin123")))
        End If

        ' The sales screen needs at least one salesman.
        If CInt(Scalar("SELECT COUNT(*) FROM dbo.Salesmen")) = 0 Then
            Exec("INSERT INTO dbo.Salesmen (SmCode, Name) VALUES (1, N'Counter')")
        End If
    End Sub

#End Region

#Region "Users"

    Public Function ValidateLogin(userName As String, password As String) As Boolean
        Dim dt = Table("SELECT UserId, UserName, PasswordHash, IsAdmin FROM dbo.Users WHERE UserName = @u AND IsActive = 1",
                       P("@u", userName))
        If dt.Rows.Count = 0 Then Return False
        Dim r = dt.Rows(0)
        If Not PasswordHasher.Verify(password, CStr(r("PasswordHash"))) Then Return False
        AppConfig.CurrentUserId = CInt(r("UserId"))
        AppConfig.CurrentUser = CStr(r("UserName"))
        AppConfig.CurrentIsAdmin = CBool(r("IsAdmin"))
        Return True
    End Function

    ''' <summary>True if the user name / password belong to an active admin (ADMIN tab). Does not change who is logged in.</summary>
    Public Function CheckAdmin(userName As String, password As String) As Boolean
        Dim dt = Table("SELECT PasswordHash FROM dbo.Users WHERE UserName = @u AND IsActive = 1 AND IsAdmin = 1", P("@u", userName.Trim()))
        Return dt.Rows.Count > 0 AndAlso PasswordHasher.Verify(password, CStr(dt.Rows(0)("PasswordHash")))
    End Function

    Public Function UserList() As DataTable
        Return Table("SELECT UserId AS [ID], UserName AS [User Name], FullName AS [Full Name], IsAdmin AS [Admin], IsActive AS [Active]
                      FROM dbo.Users ORDER BY UserName")
    End Function

    ''' <summary>
    ''' Adds (id = 0, password required) or changes a user; a blank password keeps the old one. There must always be at least
    ''' one active admin, so the last admin cannot be made a normal user or switched off. Returns the user id.
    ''' </summary>
    Public Function SaveUser(id As Integer, userName As String, fullName As String, password As String,
                             isAdmin As Boolean, isActive As Boolean) As Integer
        userName = userName.Trim()
        fullName = If(String.IsNullOrWhiteSpace(fullName), userName, fullName.Trim())
        If userName = "" Then Throw New InvalidOperationException("Enter the user name.")
        If CInt(Scalar("SELECT COUNT(*) FROM dbo.Users WHERE UserName = @u AND UserId <> @id", P("@u", userName), P("@id", id))) > 0 Then
            Throw New InvalidOperationException($"The user name ""{userName}"" is already taken.")
        End If
        If id = 0 AndAlso String.IsNullOrEmpty(password) Then Throw New InvalidOperationException("Enter a password for the new user.")
        If id <> 0 AndAlso Not (isAdmin AndAlso isActive) AndAlso
           CInt(Scalar("SELECT COUNT(*) FROM dbo.Users WHERE IsAdmin = 1 AND IsActive = 1 AND UserId <> @id", P("@id", id))) = 0 Then
            Throw New InvalidOperationException("This is the only admin. Make another user admin first, so someone can still open the ADMIN tab.")
        End If
        If id = 0 Then
            Return CInt(Scalar("INSERT INTO dbo.Users (UserName, FullName, PasswordHash, IsAdmin, IsActive) OUTPUT INSERTED.UserId
                                VALUES (@u, @f, @h, @a, @act)",
                               P("@u", userName), P("@f", fullName), P("@h", PasswordHasher.Hash(password)), P("@a", isAdmin), P("@act", isActive)))
        End If
        Exec("UPDATE dbo.Users SET UserName = @u, FullName = @f, IsAdmin = @a, IsActive = @act,
                     PasswordHash = CASE WHEN @h IS NULL THEN PasswordHash ELSE @h END
              WHERE UserId = @id",
             P("@u", userName), P("@f", fullName), P("@a", isAdmin), P("@act", isActive),
             P("@h", If(String.IsNullOrEmpty(password), Nothing, PasswordHasher.Hash(password))), P("@id", id))
        Return id
    End Function

    Public Function ChangePassword(userId As Integer, oldPassword As String, newPassword As String) As Boolean
        Dim stored = TryCast(Scalar("SELECT PasswordHash FROM dbo.Users WHERE UserId = @id", P("@id", userId)), String)
        If stored Is Nothing OrElse Not PasswordHasher.Verify(oldPassword, stored) Then Return False
        Exec("UPDATE dbo.Users SET PasswordHash = @h WHERE UserId = @id",
             P("@h", PasswordHasher.Hash(newPassword)), P("@id", userId))
        Return True
    End Function

#End Region

#Region "Lookups"

    Public Function LoadUnits() As List(Of String)
        Return Table("SELECT UnitName FROM dbo.Units ORDER BY SortOrder, UnitName").
            AsEnumerable().Select(Function(r) CStr(r("UnitName"))).ToList()
    End Function

    ''' <summary>Products with their roll summary (fabric). where = extra condition on p.</summary>
    Private Function ProductSelect(where As String) As String
        Return $"SELECT p.ProductId, p.Code, p.Barcode, p.Description, p.Unit, p.ThanMtr, p.Rate, p.CostPrice, p.StockQty,
                        p.IsActive, p.TrackRolls, ISNULL(p.OpeningQty, 0) AS OpeningQty, p.AlertQty, p.AlertThans,
                        ISNULL(r.FullRolls, 0) AS FullRolls, ISNULL(r.CutPieces, 0) AS CutPieces,
                        ISNULL(r.CutQty, 0) AS CutQty, ISNULL(r.RollQty, 0) AS RollQty
                 FROM dbo.Products p
                 LEFT JOIN (SELECT ProductId,
                                   SUM(CASE WHEN IsPiece = 0 AND Remaining = Length THEN 1 ELSE 0 END) AS FullRolls,
                                   SUM(CASE WHEN IsPiece = 1 OR Remaining < Length THEN 1 ELSE 0 END) AS CutPieces,
                                   SUM(CASE WHEN IsPiece = 1 OR Remaining < Length THEN Remaining ELSE 0 END) AS CutQty,
                                   SUM(Remaining) AS RollQty
                            FROM dbo.ProductRolls WHERE Remaining > 0 GROUP BY ProductId) r ON r.ProductId = p.ProductId
                 WHERE {where}"
    End Function

    Private Function ReadProduct(r As DataRow) As ProductInfo
        Return New ProductInfo With {
            .Id = CInt(r("ProductId")),
            .Code = Str(r, "Code"),
            .Barcode = Str(r, "Barcode"),
            .Description = Str(r, "Description"),
            .Unit = Str(r, "Unit"),
            .ThanMtr = CDec(r("ThanMtr")),
            .Rate = CDec(r("Rate")),
            .CostPrice = CDec(r("CostPrice")),
            .StockQty = CDec(r("StockQty")),
            .IsActive = CBool(r("IsActive")),
            .TrackRolls = CBool(r("TrackRolls")),
            .OpeningQty = CDec(r("OpeningQty")),
            .AlertQty = If(r.IsNull("AlertQty"), New Decimal?(), CDec(r("AlertQty"))),
            .AlertThans = If(r.IsNull("AlertThans"), New Integer?(), CInt(r("AlertThans"))),
            .FullRolls = CInt(r("FullRolls")),
            .CutPieces = CInt(r("CutPieces")),
            .CutQty = CDec(r("CutQty")),
            .RollQty = CDec(r("RollQty"))
        }
    End Function

    Public Function LoadProducts() As List(Of ProductInfo)
        Return Table(ProductSelect("p.IsActive = 1") & " ORDER BY p.Description").
            AsEnumerable().Select(Function(r) ReadProduct(r)).ToList()
    End Function

    Public Function LoadCustomers() As List(Of CustomerInfo)
        Dim list As New List(Of CustomerInfo)()
        For Each r As DataRow In Table("SELECT AccountId, Title, OpeningBalance, Phone, Address FROM dbo.Customers ORDER BY Title").Rows
            list.Add(New CustomerInfo With {
                .Id = CInt(r("AccountId")),
                .Title = Str(r, "Title"),
                .OpeningBalance = CDec(r("OpeningBalance")),
                .Phone = Str(r, "Phone"),
                .Address = Str(r, "Address")
            })
        Next
        Return list
    End Function

    Public Function CreateCustomer(title As String) As CustomerInfo
        Dim id = CInt(Scalar("INSERT INTO dbo.Customers (Title) OUTPUT INSERTED.AccountId VALUES (@t)", P("@t", title)))
        Return New CustomerInfo With {.Id = id, .Title = title}
    End Function

    ''' <summary>
    ''' Credit customer from the sales screen: a new account (id = 0) is created with its mobile and address; for an
    ''' existing account the mobile / address are updated when given (blank keeps what was saved).
    ''' </summary>
    Public Function SaveCustomerDetails(id As Integer, title As String, phone As String, address As String) As CustomerInfo
        title = title.Trim()
        If id = 0 Then
            Dim existing = Scalar("SELECT AccountId FROM dbo.Customers WHERE Title = @t", P("@t", title))
            If existing IsNot Nothing Then id = CInt(existing)
        End If
        If id = 0 Then
            id = CInt(Scalar("INSERT INTO dbo.Customers (Title, Phone, Address) OUTPUT INSERTED.AccountId VALUES (@t, @ph, @ad)",
                             P("@t", title), P("@ph", NullIfEmpty(phone)), P("@ad", NullIfEmpty(address))))
        Else
            Exec("UPDATE dbo.Customers SET Phone = ISNULL(@ph, Phone), Address = ISNULL(@ad, Address) WHERE AccountId = @id",
                 P("@ph", NullIfEmpty(phone)), P("@ad", NullIfEmpty(address)), P("@id", id))
        End If
        Dim r = Table("SELECT AccountId, Title, OpeningBalance, Phone, Address FROM dbo.Customers WHERE AccountId = @id", P("@id", id)).Rows(0)
        Return New CustomerInfo With {.Id = id, .Title = Str(r, "Title"), .OpeningBalance = CDec(r("OpeningBalance")),
                                      .Phone = Str(r, "Phone"), .Address = Str(r, "Address")}
    End Function

    Public Function LoadSalesmen() As List(Of SalesmanInfo)
        Return Table("SELECT SmCode, Name FROM dbo.Salesmen WHERE IsActive = 1 ORDER BY Name").AsEnumerable().
            Select(Function(r) New SalesmanInfo With {.Code = CInt(r("SmCode")), .Name = Str(r, "Name")}).ToList()
    End Function

    ''' <summary>Opening balance + credit invoices − credit returns − receipts.</summary>
    Public Function CustomerBalance(accountId As Integer) As Decimal
        Dim v = Scalar("SELECT c.OpeningBalance
              + ISNULL((SELECT SUM(Payable) FROM dbo.SalesInvoices WHERE AccountId = c.AccountId AND SaleType = 'CREDIT'), 0)
              - ISNULL((SELECT SUM(Payable) FROM dbo.SalesReturns  WHERE AccountId = c.AccountId AND SaleType = 'CREDIT'), 0)
              - ISNULL((SELECT SUM(Amount)  FROM dbo.Receipts      WHERE AccountId = c.AccountId), 0)
            FROM dbo.Customers c WHERE c.AccountId = @id", P("@id", accountId))
        Return If(v Is Nothing, 0D, CDec(v))
    End Function

    Public Function SalesmanName(smCode As Integer) As String
        Return TryCast(Scalar("SELECT Name FROM dbo.Salesmen WHERE SmCode = @c AND IsActive = 1", P("@c", smCode)), String)
    End Function

#End Region


#Region "Fabric rolls (Than)"

    Private Function TracksRolls(cn As SqlConnection, tx As SqlTransaction, productId As Integer) As Boolean
        Using cmd = MakeCmd(cn, tx, "SELECT TrackRolls FROM dbo.Products WHERE ProductId = @id", {P("@id", productId)})
            Dim v = cmd.ExecuteScalar()
            Return v IsNot Nothing AndAlso v IsNot DBNull.Value AndAlso CBool(v)
        End Using
    End Function

    ''' <summary>
    ''' The whole thans a line stands for: its list of lengths (if it adds up), otherwise THAN × THAN/MTR.
    ''' Anything beyond these is loose meters / gaz.
    ''' </summary>
    Private Function WholeThans(pks As Decimal, qpp As Decimal, qty As Decimal, lengths As String) As List(Of Decimal)
        Dim list = FabricLengths.Parse(lengths)
        If FabricLengths.IsList(lengths) AndAlso list IsNot Nothing AndAlso list.Count > 0 AndAlso list.Sum() <= qty + 0.0005D Then Return list
        Dim n = CInt(Math.Floor(pks))
        If n > 0 AndAlso qpp > 0 AndAlso n * qpp <= qty + 0.0005D Then Return Enumerable.Repeat(qpp, n).ToList()
        Return New List(Of Decimal)()
    End Function

    Private Sub InsertRoll(cn As SqlConnection, tx As SqlTransaction, productId As Integer, length As Decimal, isPiece As Boolean,
                           source As String, sourceNo As Integer?)
        Using cmd = MakeCmd(cn, tx, "INSERT INTO dbo.ProductRolls (ProductId, Length, Remaining, IsPiece, Source, SourceNo)
                                     VALUES (@p, @len, @len, @piece, @src, @no)",
                            {P("@p", productId), P("@len", length), P("@piece", isPiece), P("@src", source), P("@no", sourceNo)})
            cmd.ExecuteNonQuery()
        End Using
    End Sub

    ''' <summary>
    ''' Keeps the thans of a fabric product in step with a stock movement (does nothing for other products).
    ''' In  (purchase, sales return, adjustment +): one full than per length; extra meters become a cut piece.
    ''' Out (sale, purchase return, adjustment −): whole thans take full thans of that length; the other meters are cut
    ''' from an opened than / piece that is long enough, else the shortest full than that is long enough, else the
    ''' longest one and on to the next. If the thans run out, the rest is simply "oversold" (stock in meters still moves).
    ''' </summary>
    Friend Sub ApplyRolls(cn As SqlConnection, tx As SqlTransaction, productId As Integer, pks As Decimal, qpp As Decimal,
                          qty As Decimal, lengths As String, isIn As Boolean, source As String, sourceNo As Integer?)
        If qty <= 0 OrElse Not TracksRolls(cn, tx, productId) Then Return
        Dim thans = WholeThans(pks, qpp, qty, lengths)

        If isIn Then
            For Each length In thans
                InsertRoll(cn, tx, productId, length, False, source, sourceNo)
            Next
            Dim piece = qty - thans.Sum()
            If piece > 0.0005D Then InsertRoll(cn, tx, productId, piece, True, source, sourceNo)
            Return
        End If

        Dim need = qty
        For Each length In thans
            Using cmd = MakeCmd(cn, tx,
                "WITH r AS (SELECT TOP 1 Remaining FROM dbo.ProductRolls WITH (UPDLOCK, ROWLOCK)
                            WHERE ProductId = @p AND IsPiece = 0 AND Remaining = Length AND Length = @len ORDER BY RollId)
                 UPDATE r SET Remaining = 0", {P("@p", productId), P("@len", length)})
                If cmd.ExecuteNonQuery() = 1 Then need -= length
            End Using
        Next

        Dim guard = 0
        While need > 0.0005D AndAlso guard < 10000
            guard += 1
            Dim rollId As Integer, remaining As Decimal
            Using cmd = MakeCmd(cn, tx,
                "SELECT TOP 1 RollId, Remaining FROM dbo.ProductRolls WITH (UPDLOCK, ROWLOCK)
                 WHERE ProductId = @p AND Remaining > 0
                 ORDER BY CASE WHEN (IsPiece = 1 OR Remaining < Length) AND Remaining >= @need THEN 0
                               WHEN Remaining >= @need THEN 1 ELSE 2 END,
                          CASE WHEN Remaining >= @need THEN Remaining ELSE -Remaining END, RollId",
                {P("@p", productId), P("@need", need)})
                Using rd = cmd.ExecuteReader()
                    If Not rd.Read() Then Exit While
                    rollId = rd.GetInt32(0)
                    remaining = rd.GetDecimal(1)
                End Using
            End Using
            Dim take = Math.Min(need, remaining)
            Using cmd = MakeCmd(cn, tx, "UPDATE dbo.ProductRolls SET Remaining = Remaining - @take WHERE RollId = @id",
                                {P("@take", take), P("@id", rollId)})
                cmd.ExecuteNonQuery()
            End Using
            need -= take
        End While
    End Sub

    ''' <summary>The opening thans typed in the Product form (their full lengths).</summary>
    Public Function OpeningThans(productId As Integer) As List(Of Decimal)
        Return Table("SELECT Length FROM dbo.ProductRolls WHERE ProductId = @p AND Source = 'OPENING' ORDER BY RollId", P("@p", productId)).
            AsEnumerable().Select(Function(r) CDec(r("Length"))).ToList()
    End Function

    ''' <summary>Lengths left in each than / piece of a product (for display), full thans first.</summary>
    Public Function RollList(productId As Integer) As (Full As List(Of Decimal), Cut As List(Of Decimal))
        Dim full As New List(Of Decimal)(), cut As New List(Of Decimal)()
        For Each r As DataRow In Table("SELECT Remaining, CASE WHEN IsPiece = 0 AND Remaining = Length THEN 1 ELSE 0 END AS IsFull
                                        FROM dbo.ProductRolls WHERE ProductId = @p AND Remaining > 0
                                        ORDER BY IsFull DESC, Remaining DESC", P("@p", productId)).Rows
            If CInt(r("IsFull")) = 1 Then full.Add(CDec(r("Remaining"))) Else cut.Add(CDec(r("Remaining")))
        Next
        Return (full, cut)
    End Function

    ''' <summary>
    ''' Physical count of a fabric product: the thans and cut pieces now in the shop replace what the system had.
    ''' If the total length changes, the difference is recorded as a stock adjustment ("Than count") and the stock follows.
    ''' Returns the adjustment number, or Nothing when the total was already right.
    ''' </summary>
    Public Function SetRolls(productId As Integer, thans As String, pieces As String) As Integer?
        Dim full = FabricLengths.Parse(thans), cut = FabricLengths.Parse(pieces)
        If full Is Nothing Then Throw New InvalidOperationException($"The than lengths ""{thans}"" are not valid (example: 8x28+42).")
        If cut Is Nothing Then Throw New InvalidOperationException($"The cut pieces ""{pieces}"" are not valid (example: 13+7.5).")
        Dim total = full.Sum() + cut.Sum()
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim stock As Decimal, cost As Decimal, code As String, desc As String, unit As String
                    Using cmd = MakeCmd(cn, tx, "SELECT StockQty, CostPrice, Code, Description, Unit FROM dbo.Products WITH (UPDLOCK) WHERE ProductId = @p",
                                        {P("@p", productId)})
                        Using rd = cmd.ExecuteReader()
                            If Not rd.Read() Then Throw New InvalidOperationException("The product no longer exists.")
                            stock = rd.GetDecimal(0) : cost = rd.GetDecimal(1) : code = rd.GetString(2) : desc = rd.GetString(3) : unit = rd.GetString(4)
                        End Using
                    End Using
                    Using cmd = MakeCmd(cn, tx, "UPDATE dbo.ProductRolls SET Remaining = 0 WHERE ProductId = @p AND Remaining > 0", {P("@p", productId)})
                        cmd.ExecuteNonQuery()
                    End Using
                    For Each length In full
                        InsertRoll(cn, tx, productId, length, False, "COUNT", Nothing)
                    Next
                    For Each length In cut
                        InsertRoll(cn, tx, productId, length, True, "COUNT", Nothing)
                    Next

                    Dim adjNo As Integer? = Nothing
                    Dim change = total - stock
                    If change <> 0 Then
                        Dim no As Integer
                        Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(AdjNo), 0) + 1 FROM dbo.StockAdjustments WITH (UPDLOCK, HOLDLOCK)", Nothing)
                            no = CInt(cmd.ExecuteScalar())
                        End Using
                        Using cmd = MakeCmd(cn, tx,
                            "INSERT INTO dbo.StockAdjustments (AdjNo, AdjDate, Remarks, CreatedBy) VALUES (@no, @d, @r, @u);
                             INSERT INTO dbo.StockAdjustmentLines (AdjNo, LineNum, ProductId, Code, Description, Unit, StockBefore, QtyChange, StockAfter, Reason, CostPrice)
                             VALUES (@no, 1, @p, @code, @desc, @unit, @before, @chg, @after, N'Than count', @cost);
                             UPDATE dbo.Products SET StockQty = @after WHERE ProductId = @p;", {
                            P("@no", no), P("@d", Date.Today), P("@r", $"Than count: {FabricLengths.Format(full)}" & If(cut.Count > 0, $" + cut {String.Join("+", cut.Select(Function(x) Ui.Qty(x)))}", "")),
                            P("@u", AppConfig.CurrentUser), P("@p", productId), P("@code", code), P("@desc", desc), P("@unit", unit),
                            P("@before", stock), P("@chg", change), P("@after", total), P("@cost", cost)})
                            cmd.ExecuteNonQuery()
                        End Using
                        adjNo = no
                    End If
                    tx.Commit()
                    Return adjNo
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

#End Region

#Region "Sales and returns"

    Private Const LineCols As String = "ProductId, Code, Description, Unit, Pks, QtyPerPack, Qty, Rate, DiscPct, Value, Lengths"

    Private Function DocTables(isReturn As Boolean) As (Header As String, Lines As String, NoCol As String, DateCol As String)
        If isReturn Then Return ("dbo.SalesReturns", "dbo.SalesReturnLines", "ReturnNo", "ReturnDate")
        Return ("dbo.SalesInvoices", "dbo.SalesInvoiceLines", "InvoiceNo", "InvoiceDate")
    End Function

    Public Function NextDocNo(isReturn As Boolean) As Integer
        Dim t = DocTables(isReturn)
        Return CInt(Scalar($"SELECT ISNULL(MAX({t.NoCol}), 0) + 1 FROM {t.Header}"))
    End Function

    ''' <summary>
    ''' Saves an invoice or a return (header + lines) and adjusts stock in one transaction
    ''' (sale: stock −, return: stock +). Returns against an invoice are checked first.
    ''' Returns the document number used.
    ''' </summary>
    Public Function SaveSalesDocument(doc As SalesInvoiceData, isReturn As Boolean) As Integer
        Dim t = DocTables(isReturn)
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    If isReturn AndAlso doc.OrigInvoiceNo.HasValue Then ValidateReturn(cn, tx, doc)

                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, $"SELECT ISNULL(MAX({t.NoCol}), 0) + 1 FROM {t.Header} WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using

                    Dim refCol = If(isReturn, "OrigInvoiceNo", "RefNo")
                    Dim refVal As Object = If(isReturn, CObj(doc.OrigInvoiceNo), NullIfEmpty(doc.RefNo))
                    Dim headerSql = $"INSERT INTO {t.Header}
                        ({t.NoCol}, {t.DateCol}, SaleType, AccountId, AccountTitle, {refCol}, SmCode, Remarks,
                         TotalPks, TotalQty, GrossTotal, Discount, Expenses, Payable, CreatedBy)
                        VALUES (@no, @date, @type, @acc, @title, @ref, @sm, @remarks,
                                @pks, @qty, @gross, @disc, @exp, @pay, @user)"
                    Using cmd = MakeCmd(cn, tx, headerSql, {
                        P("@no", no), P("@date", doc.InvoiceDate.Date), P("@type", doc.SaleType),
                        P("@acc", doc.AccountId), P("@title", NullIfEmpty(doc.AccountTitle)),
                        P("@ref", refVal), P("@sm", doc.SmCode), P("@remarks", NullIfEmpty(doc.Remarks)),
                        P("@pks", doc.TotalPks), P("@qty", doc.TotalQty), P("@gross", doc.GrossTotal),
                        P("@disc", doc.Discount), P("@exp", doc.Expenses), P("@pay", doc.Payable),
                        P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using

                    ' Cost for profit: a sale keeps today's cost price; a return against a bill takes the cost of that bill.
                    Dim costSql = If(isReturn,
                        "ISNULL((SELECT MAX(x.UnitCost) FROM dbo.SalesInvoiceLines x WHERE x.InvoiceNo = @orig AND x.ProductId = @pid),
                                (SELECT CostPrice FROM dbo.Products WHERE ProductId = @pid))",
                        "(SELECT CostPrice FROM dbo.Products WHERE ProductId = @pid)")
                    Dim lineSql = $"INSERT INTO {t.Lines} ({t.NoCol}, LineNum, {LineCols}, UnitCost)
                        VALUES (@no, @line, @pid, @code, @desc, @unit, @pks, @qp, @qty, @rate, @disc, @value, @lengths, {costSql})"
                    Dim stockSql = $"UPDATE dbo.Products SET StockQty = StockQty {If(isReturn, "+", "-")} @qty WHERE ProductId = @pid"

                    Dim lineNum = 0
                    For Each ln In doc.Lines
                        lineNum += 1
                        Using cmd = MakeCmd(cn, tx, lineSql, {
                            P("@no", no), P("@line", lineNum), P("@pid", ln.ProductId), P("@code", NullIfEmpty(ln.Code)),
                            P("@desc", ln.Description), P("@unit", ln.Unit), P("@pks", ln.Pks), P("@qp", ln.QtyPerPack),
                            P("@qty", ln.Qty), P("@rate", ln.Rate), P("@disc", ln.DiscPct), P("@value", ln.Value),
                            P("@lengths", NullIfEmpty(ln.Lengths)), P("@orig", If(isReturn, CObj(doc.OrigInvoiceNo), Nothing))})
                            cmd.ExecuteNonQuery()
                        End Using
                        If ln.ProductId.HasValue Then
                            Using cmd = MakeCmd(cn, tx, stockSql, {P("@qty", ln.Qty), P("@pid", ln.ProductId.Value)})
                                cmd.ExecuteNonQuery()
                            End Using
                            ' Fabric: thans / pieces follow (sale = out, return = back in)
                            ApplyRolls(cn, tx, ln.ProductId.Value, ln.Pks, ln.QtyPerPack, ln.Qty, ln.Lengths,
                                       isIn:=isReturn, source:=If(isReturn, "SALE RETURN", "SALE"), sourceNo:=no)
                        End If
                    Next

                    tx.Commit()
                    doc.DocNo = no
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    ''' <summary>Loads a saved invoice or return with its lines, or Nothing if it does not exist.</summary>
    Public Function LoadSalesDocument(no As Integer, isReturn As Boolean) As SalesInvoiceData
        Dim t = DocTables(isReturn)
        Dim refExpr = If(isReturn, "CAST(h.OrigInvoiceNo AS NVARCHAR(20))", "h.RefNo")
        Dim editedCols = If(isReturn, "CAST(NULL AS NVARCHAR(50)) AS EditedBy, CAST(NULL AS DATETIME2) AS EditedAt", "h.EditedBy, h.EditedAt")
        Dim dt = Table($"SELECT h.{t.DateCol} AS DocDate, h.SaleType, h.AccountId, h.AccountTitle, {refExpr} AS RefNo,
                                h.SmCode, s.Name AS SalesmanName, h.Remarks, h.TotalPks, h.TotalQty, h.GrossTotal,
                                h.Discount, h.Expenses, h.Payable, h.CreatedBy, h.CreatedAt, {editedCols}, c.Phone AS CustomerPhone
                         FROM {t.Header} h LEFT JOIN dbo.Salesmen s ON s.SmCode = h.SmCode
                                           LEFT JOIN dbo.Customers c ON c.AccountId = h.AccountId
                         WHERE h.{t.NoCol} = @no", P("@no", no))
        If dt.Rows.Count = 0 Then Return Nothing

        Dim r = dt.Rows(0)
        Dim doc As New SalesInvoiceData With {
            .DocNo = no,
            .InvoiceDate = CDate(r("DocDate")),
            .SaleType = CStr(r("SaleType")),
            .AccountId = If(r.IsNull("AccountId"), New Integer?(), CInt(r("AccountId"))),
            .AccountTitle = Str(r, "AccountTitle"),
            .RefNo = Str(r, "RefNo"),
            .SmCode = If(r.IsNull("SmCode"), New Integer?(), CInt(r("SmCode"))),
            .SalesmanName = Str(r, "SalesmanName"),
            .Remarks = Str(r, "Remarks"),
            .TotalPks = CDec(r("TotalPks")),
            .TotalQty = CDec(r("TotalQty")),
            .GrossTotal = CDec(r("GrossTotal")),
            .Discount = CDec(r("Discount")),
            .Expenses = CDec(r("Expenses")),
            .Payable = CDec(r("Payable")),
            .CreatedBy = Str(r, "CreatedBy"),
            .CreatedAt = CDate(r("CreatedAt")),
            .EditedBy = Str(r, "EditedBy"),
            .EditedAt = If(r.IsNull("EditedAt"), New DateTime?(), CDate(r("EditedAt"))),
            .CustomerPhone = Str(r, "CustomerPhone")
        }
        If isReturn AndAlso doc.RefNo <> "" Then doc.OrigInvoiceNo = CInt(doc.RefNo)
        Using cn = Open()
            doc.Lines = ReadDocLines(cn, Nothing, no, isReturn)
        End Using
        Return doc
    End Function

    ''' <summary>Lines of an invoice that can still be returned (sold − already returned), valued at the original rate and discount.</summary>
    Public Function ReturnableLines(invoiceNo As Integer) As List(Of SalesInvoiceLine)
        Using cn = Open()
            Return ComputeReturnable(ReadDocLines(cn, Nothing, invoiceNo, False), ReadReturnedLines(cn, Nothing, invoiceNo))
        End Using
    End Function

    ''' <summary>Original lines reduced by what was already returned; lines with nothing left are dropped.</summary>
    Private Function ComputeReturnable(original As List(Of SalesInvoiceLine), returned As List(Of SalesInvoiceLine)) As List(Of SalesInvoiceLine)
        Dim remaining = SumByKey(returned)
        Dim result As New List(Of SalesInvoiceLine)()
        For Each ln In original
            Dim key = LineKey(ln)
            Dim already = 0D
            If remaining.TryGetValue(key, already) AndAlso already > 0 Then
                Dim take = Math.Min(already, ln.Qty)
                remaining(key) = already - take
                ln.Qty -= take
            End If
            If ln.Qty <= 0 Then Continue For
            If ln.Pks > 0 AndAlso ln.QtyPerPack > 0 Then ln.Pks = Math.Round(ln.Qty / ln.QtyPerPack, 3)
            ln.Value = Math.Round(ln.Qty * ln.Rate * (1D - ln.DiscPct / 100D), 2)
            If FabricLengths.Parse(ln.Lengths)?.Sum() <> ln.Qty Then ln.Lengths = Nothing
            result.Add(ln)
        Next
        Return result
    End Function

    ''' <summary>Throws if a return includes items not on the invoice, or more than is left to return.</summary>
    Private Sub ValidateReturn(cn As SqlConnection, tx As SqlTransaction, doc As SalesInvoiceData)
        Dim no = doc.OrigInvoiceNo.Value
        Using cmd = MakeCmd(cn, tx, "SELECT COUNT(*) FROM dbo.SalesInvoices WHERE InvoiceNo = @no", {P("@no", no)})
            If CInt(cmd.ExecuteScalar()) = 0 Then Throw New InvalidOperationException($"Invoice {no} does not exist.")
        End Using
        CheckReturnQuantities(ReadDocLines(cn, tx, no, False), ReadReturnedLines(cn, tx, no), doc.Lines, $"invoice {no}", "sold")
    End Sub

    ''' <summary>Every returned item must be on the original document, and in total no more than it had.</summary>
    Private Sub CheckReturnQuantities(original As List(Of SalesInvoiceLine), returned As List(Of SalesInvoiceLine),
                                      thisReturn As List(Of SalesInvoiceLine), docName As String, verb As String)
        Dim originalByKey = SumByKey(original)
        Dim returnedByKey = SumByKey(returned)
        For Each grp In thisReturn.GroupBy(Function(l) LineKey(l))
            Dim desc = grp.First().Description
            Dim had = 0D, already = 0D
            If Not originalByKey.TryGetValue(grp.Key, had) Then
                Throw New InvalidOperationException($"""{desc}"" is not on {docName}.")
            End If
            returnedByKey.TryGetValue(grp.Key, already)
            Dim thisQty = grp.Sum(Function(l) l.Qty)
            If already + thisQty > had Then
                Throw New InvalidOperationException(
                    $"""{desc}"": {verb} {Ui.Qty(had)}, already returned {Ui.Qty(already)}. " &
                    $"At most {Ui.Qty(had - already)} can be returned against {docName}.")
            End If
        Next
    End Sub

    Private Function LineKey(ln As SalesInvoiceLine) As String
        If ln.ProductId.HasValue Then Return "P" & ln.ProductId.Value
        Return "D" & ln.Description.Trim().ToUpperInvariant() & "|" & ln.Unit.ToUpperInvariant()
    End Function

    Private Function SumByKey(lines As List(Of SalesInvoiceLine)) As Dictionary(Of String, Decimal)
        Return lines.GroupBy(Function(l) LineKey(l)).ToDictionary(Function(g) g.Key, Function(g) g.Sum(Function(l) l.Qty))
    End Function

    Private Function ReadDocLines(cn As SqlConnection, tx As SqlTransaction, no As Integer, isReturn As Boolean) As List(Of SalesInvoiceLine)
        Dim t = DocTables(isReturn)
        Using cmd = MakeCmd(cn, tx, $"SELECT {LineCols} FROM {t.Lines} WHERE {t.NoCol} = @no ORDER BY LineNum", {P("@no", no)})
            Return ReadLines(cmd)
        End Using
    End Function

    Private Function ReadReturnedLines(cn As SqlConnection, tx As SqlTransaction, invoiceNo As Integer) As List(Of SalesInvoiceLine)
        Const sql = "SELECT l.ProductId, l.Code, l.Description, l.Unit, l.Pks, l.QtyPerPack, l.Qty, l.Rate, l.DiscPct, l.Value, l.Lengths
                     FROM dbo.SalesReturnLines l JOIN dbo.SalesReturns r ON r.ReturnNo = l.ReturnNo
                     WHERE r.OrigInvoiceNo = @no"
        Using cmd = MakeCmd(cn, tx, sql, {P("@no", invoiceNo)})
            Return ReadLines(cmd)
        End Using
    End Function

    Private Function ReadLines(cmd As SqlCommand) As List(Of SalesInvoiceLine)
        Dim list As New List(Of SalesInvoiceLine)()
        Using rd = cmd.ExecuteReader()
            While rd.Read()
                list.Add(New SalesInvoiceLine With {
                    .ProductId = If(rd("ProductId") Is DBNull.Value, New Integer?(), CInt(rd("ProductId"))),
                    .Code = If(rd("Code") Is DBNull.Value, "", CStr(rd("Code"))),
                    .Description = CStr(rd("Description")),
                    .Unit = CStr(rd("Unit")),
                    .Pks = CDec(rd("Pks")),
                    .QtyPerPack = CDec(rd("QtyPerPack")),
                    .Qty = CDec(rd("Qty")),
                    .Rate = CDec(rd("Rate")),
                    .DiscPct = CDec(rd("DiscPct")),
                    .Value = CDec(rd("Value")),
                    .Lengths = If(rd("Lengths") Is DBNull.Value, Nothing, CStr(rd("Lengths")))
                })
            End While
        End Using
        Return list
    End Function

    Private Function NullIfEmpty(s As String) As String
        Return If(String.IsNullOrWhiteSpace(s), Nothing, s.Trim())
    End Function

    ''' <summary>
    ''' Saves the changes to a sales invoice (Invoices → Edit); it keeps its number. Stock moves only by the change of
    ''' each product (more sold = stock down, less sold = stock back up); the thans of a changed fabric product go back
    ''' in and come out again as the new lines say. The customer balance and the cash book are read from the invoice, so
    ''' they follow by themselves. An item cannot go below what was already returned against the invoice.
    ''' </summary>
    Public Sub UpdateSalesInvoice(no As Integer, doc As SalesInvoiceData)
        If doc.Lines.Count = 0 Then Throw New InvalidOperationException("The invoice has no items.")
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Using cmd = MakeCmd(cn, tx, "SELECT COUNT(*) FROM dbo.SalesInvoices WITH (UPDLOCK) WHERE InvoiceNo = @no", {P("@no", no)})
                        If CInt(cmd.ExecuteScalar()) = 0 Then Throw New InvalidOperationException($"Invoice {no} does not exist.")
                    End Using
                    Dim oldLines = ReadDocLines(cn, tx, no, False)

                    ' Not less than what the customer has already returned
                    Dim newByKey = SumByKey(doc.Lines)
                    For Each kv In SumByKey(ReadReturnedLines(cn, tx, no))
                        Dim nowQty = 0D
                        newByKey.TryGetValue(kv.Key, nowQty)
                        If kv.Value > 0 AndAlso nowQty < kv.Value Then
                            Dim desc = If(oldLines.Concat(doc.Lines).FirstOrDefault(Function(l) LineKey(l) = kv.Key)?.Description, "An item")
                            Throw New InvalidOperationException(
                                $"""{desc}"": {Ui.Qty(kv.Value)} was already returned against invoice {no}, so the bill cannot have less than {Ui.Qty(kv.Value)} of it.")
                        End If
                    Next

                    ' Stock, product by product
                    Dim signature = Function(lines As IEnumerable(Of SalesInvoiceLine)) String.Join("|",
                        lines.Select(Function(l) $"{l.Qty:0.###};{l.Pks:0.###};{l.QtyPerPack:0.###};{l.Lengths}").OrderBy(Function(x) x))
                    Dim pids = oldLines.Concat(doc.Lines).Where(Function(l) l.ProductId.HasValue).Select(Function(l) l.ProductId.Value).Distinct().ToList()
                    For Each pid In pids
                        Dim o = oldLines.Where(Function(l) l.ProductId.HasValue AndAlso l.ProductId.Value = pid).ToList()
                        Dim n = doc.Lines.Where(Function(l) l.ProductId.HasValue AndAlso l.ProductId.Value = pid).ToList()
                        If signature(o) = signature(n) Then Continue For
                        Dim change = n.Sum(Function(l) l.Qty) - o.Sum(Function(l) l.Qty)
                        If change <> 0 Then
                            Using cmd = MakeCmd(cn, tx, "UPDATE dbo.Products SET StockQty = StockQty - @d WHERE ProductId = @p", {P("@d", change), P("@p", pid)})
                                cmd.ExecuteNonQuery()
                            End Using
                        End If
                        For Each ln In o
                            ApplyRolls(cn, tx, pid, ln.Pks, ln.QtyPerPack, ln.Qty, ln.Lengths, isIn:=True, source:="SALE EDIT", sourceNo:=no)
                        Next
                        For Each ln In n
                            ApplyRolls(cn, tx, pid, ln.Pks, ln.QtyPerPack, ln.Qty, ln.Lengths, isIn:=False, source:="SALE", sourceNo:=no)
                        Next
                    Next

                    ' Items already on the bill keep the cost they were sold at (profit); new items take today's cost price.
                    Dim oldCost As New Dictionary(Of Integer, Decimal)()
                    Using cmd = MakeCmd(cn, tx, "SELECT ProductId, MAX(UnitCost) FROM dbo.SalesInvoiceLines
                                                 WHERE InvoiceNo = @no AND ProductId IS NOT NULL AND UnitCost IS NOT NULL GROUP BY ProductId", {P("@no", no)})
                        Using rd = cmd.ExecuteReader()
                            While rd.Read()
                                oldCost(rd.GetInt32(0)) = rd.GetDecimal(1)
                            End While
                        End Using
                    End Using

                    Using cmd = MakeCmd(cn, tx,
                        "UPDATE dbo.SalesInvoices SET InvoiceDate = @date, SaleType = @type, AccountId = @acc, AccountTitle = @title,
                                SmCode = @sm, Remarks = @remarks, TotalPks = @pks, TotalQty = @qty, GrossTotal = @gross,
                                Discount = @disc, Expenses = @exp, Payable = @pay, EditedBy = @user, EditedAt = SYSDATETIME()
                         WHERE InvoiceNo = @no;
                         DELETE FROM dbo.SalesInvoiceLines WHERE InvoiceNo = @no;", {
                        P("@no", no), P("@date", doc.InvoiceDate.Date), P("@type", doc.SaleType), P("@acc", doc.AccountId),
                        P("@title", NullIfEmpty(doc.AccountTitle)), P("@sm", doc.SmCode), P("@remarks", NullIfEmpty(doc.Remarks)),
                        P("@pks", doc.TotalPks), P("@qty", doc.TotalQty), P("@gross", doc.GrossTotal), P("@disc", doc.Discount),
                        P("@exp", doc.Expenses), P("@pay", doc.Payable), P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using
                    Dim lineNum = 0
                    For Each ln In doc.Lines
                        lineNum += 1
                        Using cmd = MakeCmd(cn, tx,
                            $"INSERT INTO dbo.SalesInvoiceLines (InvoiceNo, LineNum, {LineCols}, UnitCost)
                              VALUES (@no, @line, @pid, @code, @desc, @unit, @pks, @qp, @qty, @rate, @disc, @value, @lengths,
                                      ISNULL(@cost, (SELECT CostPrice FROM dbo.Products WHERE ProductId = @pid)))", {
                            P("@no", no), P("@line", lineNum), P("@pid", ln.ProductId), P("@code", NullIfEmpty(ln.Code)),
                            P("@desc", ln.Description), P("@unit", ln.Unit), P("@pks", ln.Pks), P("@qp", ln.QtyPerPack),
                            P("@qty", ln.Qty), P("@rate", ln.Rate), P("@disc", ln.DiscPct), P("@value", ln.Value),
                            P("@lengths", NullIfEmpty(ln.Lengths)),
                            New SqlParameter("@cost", SqlDbType.Decimal) With {.Precision = 18, .Scale = 4,
                                .Value = If(ln.ProductId.HasValue AndAlso oldCost.ContainsKey(ln.ProductId.Value), CObj(oldCost(ln.ProductId.Value)), DBNull.Value)}})
                            cmd.ExecuteNonQuery()
                        End Using
                    Next
                    tx.Commit()
                    doc.DocNo = no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Sub

    ''' <summary>
    ''' Sales invoices for the Invoices screen, newest first, with what was returned against each and the net amount.
    ''' search = bill number, or part of the customer name or mobile. allDates = ignore the dates.
    ''' </summary>
    Public Function InvoiceList(search As String, allDates As Boolean, fromDate As Date, toDate As Date) As DataTable
        Return Table(
            "SELECT h.InvoiceNo AS [Bill No], h.InvoiceDate AS [Date], h.SaleType AS [Type],
                    ISNULL(h.AccountTitle, '') AS [Customer], ISNULL(c.Phone, '') AS [Mobile],
                    (SELECT COUNT(*) FROM dbo.SalesInvoiceLines l WHERE l.InvoiceNo = h.InvoiceNo) AS [Items],
                    h.Payable AS [Bill Amount], ISNULL(r.Returned, 0) AS [Returned], h.Payable - ISNULL(r.Returned, 0) AS [Net],
                    ISNULL(s.Name, '') AS [Salesman], h.CreatedBy AS [User],
                    ISNULL(h.EditedBy + ' ' + FORMAT(h.EditedAt, 'dd-MM-yy HH:mm'), '') AS [Edited]
             FROM dbo.SalesInvoices h
             LEFT JOIN dbo.Customers c ON c.AccountId = h.AccountId
             LEFT JOIN dbo.Salesmen s ON s.SmCode = h.SmCode
             OUTER APPLY (SELECT SUM(x.Payable) AS Returned FROM dbo.SalesReturns x WHERE x.OrigInvoiceNo = h.InvoiceNo) r
             WHERE (@all = 1 OR h.InvoiceDate BETWEEN @from AND @to)
               AND (@q = '' OR CAST(h.InvoiceNo AS NVARCHAR(20)) = @q OR h.AccountTitle LIKE '%' + @q + '%' OR c.Phone LIKE '%' + @q + '%')
             ORDER BY h.InvoiceNo DESC",
            P("@all", allDates), P("@from", fromDate.Date), P("@to", toDate.Date), P("@q", If(search, "").Trim()))
    End Function

    ''' <summary>The invoice number before (forward = False) or after the given one, or Nothing at the first / last.</summary>
    Public Function NeighbourInvoice(no As Integer, forward As Boolean) As Integer?
        Dim v = Scalar(If(forward, "SELECT MIN(InvoiceNo) FROM dbo.SalesInvoices WHERE InvoiceNo > @no",
                                   "SELECT MAX(InvoiceNo) FROM dbo.SalesInvoices WHERE InvoiceNo < @no"), P("@no", no))
        Return If(v Is Nothing, New Integer?(), CInt(v))
    End Function

    ''' <summary>What was returned against an invoice (sum of the refunds).</summary>
    Public Function ReturnedAgainst(invoiceNo As Integer) As Decimal
        Return CDec(If(Scalar("SELECT SUM(Payable) FROM dbo.SalesReturns WHERE OrigInvoiceNo = @no", P("@no", invoiceNo)), 0D))
    End Function

#End Region

#Region "Held bills"

    ''' <summary>Puts a bill aside (customer rush): it is kept in the database until it is taken back or deleted.</summary>
    Public Function HoldBill(doc As SalesInvoiceData) As Integer
        Dim json = System.Text.Json.JsonSerializer.Serialize(doc)
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(HoldNo), 0) + 1 FROM dbo.HeldBills WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using
                    Using cmd = MakeCmd(cn, tx, "INSERT INTO dbo.HeldBills (HoldNo, Customer, Items, Amount, Data, HeldBy)
                                                 VALUES (@no, @c, @n, @amt, @data, @user)", {
                        P("@no", no), P("@c", NullIfEmpty(doc.AccountTitle)), P("@n", doc.Lines.Count), P("@amt", doc.Payable),
                        P("@data", json), P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using
                    tx.Commit()
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    Public Function HeldBillList() As DataTable
        Return Table("SELECT HoldNo AS [Hold No], FORMAT(HeldAt, 'dd-MM-yy hh:mm tt') AS [Held At], ISNULL(Customer, '') AS [Customer],
                             Items AS [Items], Amount AS [Amount], HeldBy AS [Held By]
                      FROM dbo.HeldBills ORDER BY HoldNo")
    End Function

    Public Function HeldBillCount() As Integer
        Return CInt(Scalar("SELECT COUNT(*) FROM dbo.HeldBills"))
    End Function

    ''' <summary>Takes a held bill back (it is removed from the held list), or Nothing if it is no longer there.</summary>
    Public Function TakeHeldBill(holdNo As Integer) As SalesInvoiceData
        Dim json = TryCast(Scalar("DELETE FROM dbo.HeldBills OUTPUT DELETED.Data WHERE HoldNo = @no", P("@no", holdNo)), String)
        If json Is Nothing Then Return Nothing
        Return System.Text.Json.JsonSerializer.Deserialize(Of SalesInvoiceData)(json)
    End Function

    Public Sub DeleteHeldBill(holdNo As Integer)
        Exec("DELETE FROM dbo.HeldBills WHERE HoldNo = @no", P("@no", holdNo))
    End Sub

#End Region

#Region "Stock"

    ''' <summary>Which products to list in the stock report.</summary>
    Public Enum StockFilter
        All = 0
        Low = 1
        OutOfStock = 2
        Negative = 3
    End Enum

    ''' <summary>
    ''' Active products with stock, stock value at cost and at sale rate, and purchases / sales / returns in the period.
    ''' Sales value is after line discounts, before invoice-level discount.
    ''' </summary>
    Public Function StockReport(search As String, unit As String, filter As StockFilter, lowLevel As Decimal,
                                fromDate As Date, toDate As Date) As DataTable
        Return Table(
            "SELECT p.ProductId AS [ID], p.Code AS [Code], p.Description AS [Description], p.Unit AS [Unit],
                    p.CostPrice AS [Cost], p.Rate AS [Rate], p.StockQty AS [Stock Qty],
                    CASE WHEN p.TrackRolls = 1 THEN CAST(ISNULL(th.FullRolls, 0) AS NVARCHAR(10)) ELSE N'' END AS [Than],
                    CAST(p.StockQty * p.CostPrice AS DECIMAL(18,2)) AS [Stock Value],
                    CAST(p.StockQty * p.Rate AS DECIMAL(18,2)) AS [Sale Value],
                    ISNULL(pu.PurQty, 0) AS [Purchased],
                    ISNULL(s.SoldQty, 0) AS [Sold Qty], ISNULL(r.RetQty, 0) AS [Returned],
                    ISNULL(s.SoldQty, 0) - ISNULL(r.RetQty, 0) AS [Net Sold],
                    ISNULL(s.SoldValue, 0) - ISNULL(r.RetValue, 0) AS [Sales Value],
                    ls.LastSold AS [Last Sold]
             FROM dbo.Products p
             OUTER APPLY (SELECT SUM(l.Qty) AS SoldQty, SUM(l.Value) AS SoldValue
                          FROM dbo.SalesInvoiceLines l JOIN dbo.SalesInvoices h ON h.InvoiceNo = l.InvoiceNo
                          WHERE l.ProductId = p.ProductId AND h.InvoiceDate BETWEEN @from AND @to) s
             OUTER APPLY (SELECT SUM(l.Qty) AS RetQty, SUM(l.Value) AS RetValue
                          FROM dbo.SalesReturnLines l JOIN dbo.SalesReturns h ON h.ReturnNo = l.ReturnNo
                          WHERE l.ProductId = p.ProductId AND h.ReturnDate BETWEEN @from AND @to) r
             OUTER APPLY (SELECT ISNULL((SELECT SUM(l.Qty)
                                         FROM dbo.PurchaseLines l JOIN dbo.Purchases h ON h.PurchaseNo = l.PurchaseNo
                                         WHERE l.ProductId = p.ProductId AND h.AddsStock = 1 AND h.PurchaseDate BETWEEN @from AND @to), 0)
                               - ISNULL((SELECT SUM(l.Qty)
                                         FROM dbo.PurchaseReturnLines l JOIN dbo.PurchaseReturns h ON h.PReturnNo = l.PReturnNo
                                         WHERE l.ProductId = p.ProductId AND h.ReturnDate BETWEEN @from AND @to), 0) AS PurQty) pu
             OUTER APPLY (SELECT SUM(CASE WHEN IsPiece = 0 AND Remaining = Length THEN 1 ELSE 0 END) AS FullRolls
                          FROM dbo.ProductRolls WHERE ProductId = p.ProductId AND Remaining > 0) th
             OUTER APPLY (SELECT MAX(h.InvoiceDate) AS LastSold
                          FROM dbo.SalesInvoiceLines l JOIN dbo.SalesInvoices h ON h.InvoiceNo = l.InvoiceNo
                          WHERE l.ProductId = p.ProductId) ls
             WHERE p.IsActive = 1
               AND (@q = '' OR p.Code LIKE @q + '%' OR p.Barcode = @q OR p.Description LIKE '%' + @q + '%')
               AND (@unit = 'ALL' OR p.Unit = @unit)
               AND (@show = 0 OR (@show = 1 AND p.StockQty <= @low) OR (@show = 2 AND p.StockQty <= 0) OR (@show = 3 AND p.StockQty < 0))
             ORDER BY p.Description",
            P("@q", If(search, "").Trim()), P("@unit", If(String.IsNullOrEmpty(unit), "ALL", unit)),
            P("@show", CInt(filter)), P("@low", lowLevel), P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Purchases and returns (in) and sales (out) of one product in the period, newest first.</summary>
    Public Function ProductMovements(productId As Integer, fromDate As Date, toDate As Date) As DataTable
        Return Table(
            "SELECT [Date], [Type], [No], [Party], [Out], [In], [Rate], [Value] FROM (
                SELECT h.InvoiceDate AS [Date], 'SALE' AS [Type], h.InvoiceNo AS [No], ISNULL(h.AccountTitle, '') AS [Party],
                       l.Qty AS [Out], CAST(NULL AS DECIMAL(18,3)) AS [In], l.Rate AS [Rate], l.Value AS [Value], 1 AS Ord
                  FROM dbo.SalesInvoiceLines l JOIN dbo.SalesInvoices h ON h.InvoiceNo = l.InvoiceNo
                 WHERE l.ProductId = @pid AND h.InvoiceDate BETWEEN @from AND @to
                UNION ALL
                SELECT h.ReturnDate, 'RETURN', h.ReturnNo, ISNULL(h.AccountTitle, ''), NULL, l.Qty, l.Rate, l.Value, 2
                  FROM dbo.SalesReturnLines l JOIN dbo.SalesReturns h ON h.ReturnNo = l.ReturnNo
                 WHERE l.ProductId = @pid AND h.ReturnDate BETWEEN @from AND @to
                UNION ALL
                SELECT h.PurchaseDate, CASE WHEN h.AddsStock = 1 THEN 'PURCHASE' ELSE 'PUR. RECORD' END, h.PurchaseNo,
                       ISNULL(h.SupplierTitle, ''), NULL, CASE WHEN h.AddsStock = 1 THEN l.Qty END, l.Rate, l.Value, 0
                  FROM dbo.PurchaseLines l JOIN dbo.Purchases h ON h.PurchaseNo = l.PurchaseNo
                 WHERE l.ProductId = @pid AND h.PurchaseDate BETWEEN @from AND @to
                UNION ALL
                SELECT h.ReturnDate, 'PUR. RETURN', h.PReturnNo, ISNULL(h.SupplierTitle, ''), l.Qty, NULL, l.Rate, l.Value, 3
                  FROM dbo.PurchaseReturnLines l JOIN dbo.PurchaseReturns h ON h.PReturnNo = l.PReturnNo
                 WHERE l.ProductId = @pid AND h.ReturnDate BETWEEN @from AND @to
                UNION ALL
                SELECT a.AdjDate, 'ADJUSTMENT', a.AdjNo, l.Reason,
                       CASE WHEN l.QtyChange < 0 THEN -l.QtyChange END, CASE WHEN l.QtyChange > 0 THEN l.QtyChange END,
                       l.CostPrice, CAST(ABS(l.QtyChange) * l.CostPrice AS DECIMAL(18,2)), 4
                  FROM dbo.StockAdjustmentLines l JOIN dbo.StockAdjustments a ON a.AdjNo = l.AdjNo
                 WHERE l.ProductId = @pid AND a.AdjDate BETWEEN @from AND @to
             ) t ORDER BY [Date] DESC, Ord, [No] DESC",
            P("@pid", productId), P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>
    ''' Stock Analysis → "Bought from": every supplier this product was bought from (all time) — bills, quantity, average /
    ''' lowest / highest / last rate, what was returned to them, and (fabric) how many of their thans are still in the shop.
    ''' Opening stock typed in the Product form is shown as its own row.
    ''' </summary>
    Public Function ProductSuppliers(productId As Integer) As DataTable
        Return Table("
            SELECT x.Supplier AS [Supplier], x.Bills AS [Bills], x.QtyBought AS [Qty Bought],
                   ISNULL(pr.QtyBack, 0) AS [Returned],
                   x.AvgRate AS [Avg Rate], x.LowRate AS [Lowest Rate], x.HighRate AS [Highest Rate],
                   lr.Rate AS [Last Rate], x.LastDate AS [Last Bought],
                   ISNULL(st.Thans, 0) AS [Than in Shop], ISNULL(st.Qty, 0) AS [Qty in Shop (than)]
            FROM (SELECT ISNULL(h.SupplierTitle, '(no supplier)') AS Supplier, COUNT(DISTINCT h.PurchaseNo) AS Bills,
                         SUM(l.Qty) AS QtyBought,
                         CAST(SUM(l.Value) / NULLIF(SUM(l.Qty), 0) AS DECIMAL(18,2)) AS AvgRate,
                         MIN(l.Rate) AS LowRate, MAX(l.Rate) AS HighRate, MAX(h.PurchaseDate) AS LastDate
                  FROM dbo.PurchaseLines l JOIN dbo.Purchases h ON h.PurchaseNo = l.PurchaseNo
                  WHERE l.ProductId = @pid AND h.AddsStock = 1
                  GROUP BY ISNULL(h.SupplierTitle, '(no supplier)')) x
            OUTER APPLY (SELECT TOP 1 l.Rate FROM dbo.PurchaseLines l JOIN dbo.Purchases h ON h.PurchaseNo = l.PurchaseNo
                         WHERE l.ProductId = @pid AND h.AddsStock = 1 AND ISNULL(h.SupplierTitle, '(no supplier)') = x.Supplier
                         ORDER BY h.PurchaseDate DESC, h.PurchaseNo DESC) lr
            OUTER APPLY (SELECT SUM(l.Qty) AS QtyBack FROM dbo.PurchaseReturnLines l JOIN dbo.PurchaseReturns h ON h.PReturnNo = l.PReturnNo
                         WHERE l.ProductId = @pid AND ISNULL(h.SupplierTitle, '(no supplier)') = x.Supplier) pr
            OUTER APPLY (SELECT COUNT(*) AS Thans, SUM(r.Remaining) AS Qty FROM dbo.ProductRolls r JOIN dbo.Purchases h ON h.PurchaseNo = r.SourceNo
                         WHERE r.ProductId = @pid AND r.Source = 'PURCHASE' AND r.Remaining > 0
                           AND ISNULL(h.SupplierTitle, '(no supplier)') = x.Supplier) st
            UNION ALL
            SELECT '(Opening stock - old)', NULL,
                   CASE WHEN ISNULL(o.Total, 0) > 0 THEN o.Total WHEN ISNULL(p.OpeningQty, 0) > 0 THEN p.OpeningQty END,
                   NULL, NULL, NULL, NULL, NULL, NULL, ISNULL(o.Thans, 0), ISNULL(o.Qty, 0)
            FROM dbo.Products p
            OUTER APPLY (SELECT SUM(CASE WHEN Remaining > 0 THEN 1 ELSE 0 END) AS Thans,
                                SUM(Remaining) AS Qty, SUM(Length) AS Total
                         FROM dbo.ProductRolls WHERE ProductId = p.ProductId AND Source = 'OPENING') o
            WHERE p.ProductId = @pid AND (ISNULL(p.OpeningQty, 0) > 0 OR ISNULL(o.Total, 0) > 0)
            ORDER BY [Last Bought] DESC",
            P("@pid", productId))
    End Function

#End Region

#Region "Receipts and statement"

    Public Function NextReceiptNo() As Integer
        Return NextVoucherNo(forSupplier:=False)
    End Function

    Public Function SaveReceipt(receiptDate As Date, accountId As Integer, amount As Decimal,
                                mode As String, refNo As String, remarks As String) As Integer
        Return SaveVoucher(False, receiptDate, accountId, amount, mode, refNo, remarks)
    End Function

    ''' <summary>Ledger rows (credit sales = debit; credit returns and receipts = credit) between two dates, plus the opening balance.</summary>
    Public Function AccountStatement(accountId As Integer, fromDate As Date, toDate As Date, ByRef opening As Decimal) As DataTable
        opening = CDec(If(Scalar("SELECT c.OpeningBalance
              + ISNULL((SELECT SUM(Payable) FROM dbo.SalesInvoices WHERE AccountId = c.AccountId AND SaleType = 'CREDIT' AND InvoiceDate < @from), 0)
              - ISNULL((SELECT SUM(Payable) FROM dbo.SalesReturns  WHERE AccountId = c.AccountId AND SaleType = 'CREDIT' AND ReturnDate  < @from), 0)
              - ISNULL((SELECT SUM(Amount)  FROM dbo.Receipts      WHERE AccountId = c.AccountId AND ReceiptDate < @from), 0)
            FROM dbo.Customers c WHERE c.AccountId = @id", P("@id", accountId), P("@from", fromDate.Date)), 0D))

        Return Table("SELECT TxnDate, TxnType, DocNo, Details, Debit, Credit FROM (
                SELECT InvoiceDate AS TxnDate, 1 AS Ord, 'SALE' AS TxnType, InvoiceNo AS DocNo,
                       ISNULL(Remarks, '') AS Details, Payable AS Debit, CAST(0 AS DECIMAL(18,2)) AS Credit
                  FROM dbo.SalesInvoices WHERE AccountId = @id AND SaleType = 'CREDIT' AND InvoiceDate BETWEEN @from AND @to
                UNION ALL
                SELECT ReturnDate, 2, 'RETURN', ReturnNo,
                       CASE WHEN OrigInvoiceNo IS NULL THEN ISNULL(Remarks, '') ELSE 'Against Inv. ' + CAST(OrigInvoiceNo AS NVARCHAR(20)) END,
                       0, Payable
                  FROM dbo.SalesReturns WHERE AccountId = @id AND SaleType = 'CREDIT' AND ReturnDate BETWEEN @from AND @to
                UNION ALL
                SELECT ReceiptDate, 3, 'RECEIPT', ReceiptNo, Mode + ISNULL(' ' + RefNo, ''), 0, Amount
                  FROM dbo.Receipts WHERE AccountId = @id AND ReceiptDate BETWEEN @from AND @to
            ) t ORDER BY TxnDate, Ord, DocNo",
            P("@id", accountId), P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

#End Region

#Region "Suppliers and purchases"

    Public Function LoadSuppliers() As List(Of CustomerInfo)
        Dim list As New List(Of CustomerInfo)()
        For Each r As DataRow In Table("SELECT SupplierId, Title, OpeningBalance FROM dbo.Suppliers ORDER BY Title").Rows
            list.Add(New CustomerInfo With {.Id = CInt(r("SupplierId")), .Title = Str(r, "Title"), .OpeningBalance = CDec(r("OpeningBalance"))})
        Next
        Return list
    End Function

    ''' <summary>Customers or suppliers.</summary>
    Public Function LoadParties(forSupplier As Boolean) As List(Of CustomerInfo)
        Return If(forSupplier, LoadSuppliers(), LoadCustomers())
    End Function

    Public Function CreateParty(forSupplier As Boolean, title As String) As CustomerInfo
        If Not forSupplier Then Return CreateCustomer(title)
        Dim id = CInt(Scalar("INSERT INTO dbo.Suppliers (Title) OUTPUT INSERTED.SupplierId VALUES (@t)", P("@t", title)))
        Return New CustomerInfo With {.Id = id, .Title = title}
    End Function

    ''' <summary>What we owe the supplier: opening balance + credit purchases − credit purchase returns − payments.</summary>
    Public Function SupplierBalance(supplierId As Integer) As Decimal
        Dim v = Scalar("SELECT s.OpeningBalance
              + ISNULL((SELECT SUM(Payable) FROM dbo.Purchases WHERE SupplierId = s.SupplierId AND PurchaseType = 'CREDIT'), 0)
              - ISNULL((SELECT SUM(Payable) FROM dbo.PurchaseReturns WHERE SupplierId = s.SupplierId AND ReturnType = 'CREDIT'), 0)
              - ISNULL((SELECT SUM(Amount)  FROM dbo.SupplierPayments WHERE SupplierId = s.SupplierId), 0)
            FROM dbo.Suppliers s WHERE s.SupplierId = @id", P("@id", supplierId))
        Return If(v Is Nothing, 0D, CDec(v))
    End Function

    Public Function PartyBalance(forSupplier As Boolean, id As Integer) As Decimal
        Return If(forSupplier, SupplierBalance(id), CustomerBalance(id))
    End Function

    ''' <summary>The most recent purchase price of a product, or Nothing if it was never purchased.</summary>
    Public Function LastPurchase(productId As Integer) As (Rate As Decimal, PurchaseDate As Date, Supplier As String)?
        Dim dt = Table("SELECT TOP 1 l.Rate, h.PurchaseDate, ISNULL(h.SupplierTitle, '') AS Supplier
                        FROM dbo.PurchaseLines l JOIN dbo.Purchases h ON h.PurchaseNo = l.PurchaseNo
                        WHERE l.ProductId = @pid ORDER BY h.PurchaseDate DESC, h.PurchaseNo DESC", P("@pid", productId))
        If dt.Rows.Count = 0 Then Return Nothing
        Dim r = dt.Rows(0)
        Return (CDec(r("Rate")), CDate(r("PurchaseDate")), CStr(r("Supplier")))
    End Function

    Public Function NextPurchaseNo() As Integer
        Return CInt(Scalar("SELECT ISNULL(MAX(PurchaseNo), 0) + 1 FROM dbo.Purchases"))
    End Function

    ''' <summary>
    ''' Saves a purchase, adds the stock and updates each product's cost price as a weighted average.
    ''' The unit cost of a line includes its share of the bill discount and expenses (landed cost).
    ''' Every line must be a product from the list. Returns the purchase number.
    ''' </summary>
    Public Function SavePurchase(doc As SalesInvoiceData) As Integer
        If doc.Lines.Any(Function(l) Not l.ProductId.HasValue) Then
            Throw New InvalidOperationException("Every purchase line must be a product from the product list.")
        End If
        ' Spread bill discount and expenses over the lines in proportion to their value.
        Dim factor = If(doc.GrossTotal = 0, 1D, doc.Payable / doc.GrossTotal)

        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(PurchaseNo), 0) + 1 FROM dbo.Purchases WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using

                    Using cmd = MakeCmd(cn, tx,
                        "INSERT INTO dbo.Purchases (PurchaseNo, PurchaseDate, PurchaseType, SupplierId, SupplierTitle, BillNo, Remarks,
                                                    TotalPks, TotalQty, GrossTotal, Discount, Expenses, Payable, CreatedBy, AddsStock)
                         VALUES (@no, @date, @type, @sup, @title, @bill, @remarks, @pks, @qty, @gross, @disc, @exp, @pay, @user, @adds)", {
                        P("@no", no), P("@date", doc.InvoiceDate.Date), P("@type", doc.SaleType), P("@sup", doc.AccountId),
                        P("@title", NullIfEmpty(doc.AccountTitle)), P("@bill", NullIfEmpty(doc.RefNo)), P("@remarks", NullIfEmpty(doc.Remarks)),
                        P("@pks", doc.TotalPks), P("@qty", doc.TotalQty), P("@gross", doc.GrossTotal), P("@disc", doc.Discount),
                        P("@exp", doc.Expenses), P("@pay", doc.Payable), P("@user", AppConfig.CurrentUser), P("@adds", doc.AddsStock)})
                        cmd.ExecuteNonQuery()
                    End Using

                    Dim lineSql = $"INSERT INTO dbo.PurchaseLines (PurchaseNo, LineNum, {LineCols}, UnitCost, SaleRate)
                        VALUES (@no, @line, @pid, @code, @desc, @unit, @pks, @qp, @qty, @rate, @disc, @value, @lengths, @cost, @sale)"
                    ' Right-hand sides use the values before the update, so the average uses the old stock and cost.
                    ' A cost of 0 means "not known yet" (e.g. products entered without cost): then the new price becomes the cost
                    ' instead of being averaged with 0.
                    Const stockSql = "UPDATE dbo.Products SET
                            CostPrice = CASE WHEN StockQty > 0 AND CostPrice > 0
                                             THEN ROUND((StockQty * CostPrice + @qty * @cost) / (StockQty + @qty), 2)
                                             ELSE ROUND(@cost, 2) END,
                            StockQty = StockQty + @qty
                        WHERE ProductId = @pid"

                    Dim lineNum = 0
                    For Each ln In doc.Lines
                        lineNum += 1
                        Dim unitCost = If(ln.Qty = 0, 0D, Math.Round(ln.Value * factor / ln.Qty, 4))
                        Using cmd = MakeCmd(cn, tx, lineSql, {
                            P("@no", no), P("@line", lineNum), P("@pid", ln.ProductId), P("@code", NullIfEmpty(ln.Code)),
                            P("@desc", ln.Description), P("@unit", ln.Unit), P("@pks", ln.Pks), P("@qp", ln.QtyPerPack),
                            P("@qty", ln.Qty), P("@rate", ln.Rate), P("@disc", ln.DiscPct), P("@value", ln.Value), P("@cost", unitCost),
                            P("@lengths", NullIfEmpty(ln.Lengths)),
                            P("@sale", ln.SaleRate)})
                            cmd.ExecuteNonQuery()
                        End Using
                        ' "Add to stock" off = the purchase is only a record: stock, thans and cost stay as they are.
                        If doc.AddsStock Then
                            ' The first purchase settles the opening stock typed in the Product form: either it is the
                            ' same goods (taken out here, so they are not counted twice) or it stays as separate stock.
                            If ln.ReplacesOpening Then
                                Using cmd = MakeCmd(cn, tx,
                                    "UPDATE dbo.Products SET StockQty = StockQty - ISNULL(OpeningQty, 0) WHERE ProductId = @pid AND OpeningQty > 0;
                                     UPDATE dbo.ProductRolls SET Remaining = 0 WHERE ProductId = @pid AND Source = 'OPENING' AND Remaining > 0;",
                                    {P("@pid", ln.ProductId.Value)})
                                    cmd.ExecuteNonQuery()
                                End Using
                            End If
                            Using cmd = MakeCmd(cn, tx, "UPDATE dbo.Products SET OpeningQty = 0 WHERE ProductId = @pid AND OpeningQty <> 0",
                                                {P("@pid", ln.ProductId.Value)})
                                cmd.ExecuteNonQuery()
                            End Using
                        End If
                        If doc.AddsStock AndAlso ln.Qty > 0 Then
                            Using cmd = MakeCmd(cn, tx, stockSql, {P("@qty", ln.Qty), P("@cost", unitCost), P("@pid", ln.ProductId.Value)})
                                cmd.ExecuteNonQuery()
                            End Using
                            ' Fabric: one than per length on the bill (e.g. 8x28 = eight thans of 28)
                            ApplyRolls(cn, tx, ln.ProductId.Value, ln.Pks, ln.QtyPerPack, ln.Qty, ln.Lengths,
                                       isIn:=True, source:="PURCHASE", sourceNo:=no)
                        End If
                        If ln.SaleRate.HasValue AndAlso ln.SaleRate.Value > 0 Then
                            Using cmd = MakeCmd(cn, tx, "UPDATE dbo.Products SET Rate = @r WHERE ProductId = @pid",
                                                {P("@r", ln.SaleRate.Value), P("@pid", ln.ProductId.Value)})
                                cmd.ExecuteNonQuery()
                            End Using
                        End If
                    Next

                    tx.Commit()
                    doc.DocNo = no
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    Public Function LoadPurchase(no As Integer) As SalesInvoiceData
        Using cn = Open()
            Return LoadPurchase(cn, Nothing, no)
        End Using
    End Function

    Private Function LoadPurchase(cn As SqlConnection, tx As SqlTransaction, no As Integer) As SalesInvoiceData
        Dim doc As SalesInvoiceData
        Using cmd = MakeCmd(cn, tx, "SELECT PurchaseDate, PurchaseType, SupplierId, SupplierTitle, BillNo, Remarks, TotalPks, TotalQty,
                                            GrossTotal, Discount, Expenses, Payable, CreatedBy, AddsStock, EditedBy, EditedAt
                                     FROM dbo.Purchases WHERE PurchaseNo = @no", {P("@no", no)})
            Dim dt As New DataTable()
            Using rd = cmd.ExecuteReader()
                dt.Load(rd)
            End Using
            If dt.Rows.Count = 0 Then Return Nothing
            Dim r = dt.Rows(0)
            doc = New SalesInvoiceData With {
                .DocNo = no, .InvoiceDate = CDate(r("PurchaseDate")), .SaleType = CStr(r("PurchaseType")),
                .AccountId = If(r.IsNull("SupplierId"), New Integer?(), CInt(r("SupplierId"))),
                .AccountTitle = Str(r, "SupplierTitle"), .RefNo = Str(r, "BillNo"), .Remarks = Str(r, "Remarks"),
                .TotalPks = CDec(r("TotalPks")), .TotalQty = CDec(r("TotalQty")), .GrossTotal = CDec(r("GrossTotal")),
                .Discount = CDec(r("Discount")), .Expenses = CDec(r("Expenses")), .Payable = CDec(r("Payable")),
                .CreatedBy = Str(r, "CreatedBy"), .AddsStock = CBool(r("AddsStock")),
                .EditedBy = Str(r, "EditedBy"), .EditedAt = If(r.IsNull("EditedAt"), New DateTime?(), CDate(r("EditedAt")))}
        End Using
        Using cmd = MakeCmd(cn, tx, $"SELECT {LineCols}, SaleRate FROM dbo.PurchaseLines WHERE PurchaseNo = @no ORDER BY LineNum", {P("@no", no)})
            doc.Lines = ReadLines(cmd)
        End Using
        Using cmd = MakeCmd(cn, tx, "SELECT SaleRate FROM dbo.PurchaseLines WHERE PurchaseNo = @no ORDER BY LineNum", {P("@no", no)})
            Using rd = cmd.ExecuteReader()
                Dim i = 0
                While rd.Read() AndAlso i < doc.Lines.Count
                    doc.Lines(i).SaleRate = If(rd.IsDBNull(0), New Decimal?(), rd.GetDecimal(0))
                    i += 1
                End While
            End Using
        End Using
        Return doc
    End Function

    ''' <summary>
    ''' Corrects a saved purchase. Stock, thans and average cost change by the difference between the old and the new
    ''' bill, so the result is the same as if the bill had been entered right the first time. Refused when a line would go
    ''' below what was already returned to the supplier, or when fabric thans of this bill were already sold / cut and
    ''' their quantity or lengths change (use Purchase Return / Stock Adjustment then). The number stays the same.
    ''' </summary>
    Public Sub UpdatePurchase(no As Integer, doc As SalesInvoiceData)
        If doc.Lines.Count = 0 Then Throw New InvalidOperationException("The purchase has no lines.")
        If doc.Lines.Any(Function(l) Not l.ProductId.HasValue) Then
            Throw New InvalidOperationException("Every purchase line must be a product from the product list.")
        End If
        Dim factor = If(doc.GrossTotal = 0, 1D, doc.Payable / doc.GrossTotal)

        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim old = LoadPurchase(cn, tx, no)
                    If old Is Nothing Then Throw New InvalidOperationException($"Purchase {no} does not exist.")
                    Dim oldCosts As New Dictionary(Of Integer, Decimal)() ' line no → unit cost saved with the old line
                    Using cmd = MakeCmd(cn, tx, "SELECT LineNum, UnitCost FROM dbo.PurchaseLines WHERE PurchaseNo = @no", {P("@no", no)})
                        Using rd = cmd.ExecuteReader()
                            While rd.Read()
                                oldCosts(rd.GetInt32(0)) = rd.GetDecimal(1)
                            End While
                        End Using
                    End Using

                    ' Per product: quantity, value at cost, and the thans (sorted) — before and after.
                    Dim oldBy As New Dictionary(Of Integer, (Qty As Decimal, Value As Decimal, Thans As String))()
                    Dim newBy As New Dictionary(Of Integer, (Qty As Decimal, Value As Decimal, Thans As String))()
                    Dim thansOf = Function(ln As SalesInvoiceLine) String.Join("+",
                        If(FabricLengths.IsList(ln.Lengths), FabricLengths.Parse(ln.Lengths), New List(Of Decimal)()).
                        Concat(If(FabricLengths.IsList(ln.Lengths), New List(Of Decimal)(), Enumerable.Repeat(ln.QtyPerPack, CInt(Math.Floor(ln.Pks))))).
                        Select(Function(x) x.ToString("0.###", Globalization.CultureInfo.InvariantCulture)))
                    If old.AddsStock Then
                        For i = 0 To old.Lines.Count - 1
                            Dim ln = old.Lines(i)
                            Dim cost = If(oldCosts.ContainsKey(i + 1), oldCosts(i + 1), 0D)
                            Dim cur = If(oldBy.ContainsKey(ln.ProductId.Value), oldBy(ln.ProductId.Value), (0D, 0D, ""))
                            oldBy(ln.ProductId.Value) = (cur.Item1 + ln.Qty, cur.Item2 + ln.Qty * cost, cur.Item3 & "|" & thansOf(ln))
                        Next
                    End If
                    If doc.AddsStock Then
                        For Each ln In doc.Lines
                            Dim cost = If(ln.Qty = 0, 0D, Math.Round(ln.Value * factor / ln.Qty, 4))
                            Dim cur = If(newBy.ContainsKey(ln.ProductId.Value), newBy(ln.ProductId.Value), (0D, 0D, ""))
                            newBy(ln.ProductId.Value) = (cur.Item1 + ln.Qty, cur.Item2 + ln.Qty * cost, cur.Item3 & "|" & thansOf(ln))
                        Next
                    End If

                    ' Rule 1: never below what was already returned to the supplier against this bill.
                    Dim returned = SumByKey(ReadPurchaseReturnedLines(cn, tx, no))
                    For Each kv In returned
                        If Not kv.Key.StartsWith("P") Then Continue For
                        Dim pid = CInt(kv.Key.Substring(1))
                        Dim newQty = doc.Lines.Where(Function(l) l.ProductId.Value = pid).Sum(Function(l) l.Qty)
                        If newQty < kv.Value Then
                            Dim desc = If(old.Lines.FirstOrDefault(Function(l) l.ProductId.Value = pid)?.Description, "An item")
                            Throw New InvalidOperationException($"""{desc}"": {Ui.Qty(kv.Value)} was already returned to the supplier against this bill, " &
                                                                $"so the purchase cannot be less than that.")
                        End If
                    Next

                    For Each pid In oldBy.Keys.Union(newBy.Keys).ToList()
                        Dim o = If(oldBy.ContainsKey(pid), oldBy(pid), (0D, 0D, ""))
                        Dim n = If(newBy.ContainsKey(pid), newBy(pid), (0D, 0D, ""))
                        Dim fabric = TracksRolls(cn, tx, pid)
                        Dim sortedOld = String.Join("+", o.Item3.Split({"|"c, "+"c}, StringSplitOptions.RemoveEmptyEntries).OrderBy(Function(x) x))
                        Dim sortedNew = String.Join("+", n.Item3.Split({"|"c, "+"c}, StringSplitOptions.RemoveEmptyEntries).OrderBy(Function(x) x))
                        Dim rollsChange = fabric AndAlso (o.Item1 <> n.Item1 OrElse sortedOld <> sortedNew)

                        ' Rule 2: fabric thans of this bill already sold / cut → their quantity can no longer be edited.
                        If rollsChange Then
                            Using cmd = MakeCmd(cn, tx, "SELECT COUNT(*) FROM dbo.ProductRolls
                                                         WHERE ProductId = @p AND Source = 'PURCHASE' AND SourceNo = @no AND Remaining < Length",
                                                {P("@p", pid), P("@no", no)})
                                If CInt(cmd.ExecuteScalar()) > 0 Then
                                    Dim desc = If(old.Lines.Concat(doc.Lines).FirstOrDefault(Function(l) l.ProductId.Value = pid)?.Description, "An item")
                                    Throw New InvalidOperationException(
                                        $"""{desc}"": thans from this bill were already sold or cut, so its quantity / thans cannot be edited. " &
                                        "You can still change prices and the other details. Use Purchase Return or Stock Adjustment to correct the quantity.")
                                End If
                            End Using
                        End If

                        ' Average cost: take the old line out, put the new one in.
                        Dim stock As Decimal, cost As Decimal
                        Using cmd = MakeCmd(cn, tx, "SELECT StockQty, CostPrice FROM dbo.Products WITH (UPDLOCK) WHERE ProductId = @p", {P("@p", pid)})
                            Using rd = cmd.ExecuteReader()
                                rd.Read()
                                stock = rd.GetDecimal(0) : cost = rd.GetDecimal(1)
                            End Using
                        End Using
                        Dim baseQty = stock - o.Item1, baseValue = stock * cost - o.Item2
                        Dim newCost = cost
                        If baseQty > 0 AndAlso cost > 0 AndAlso baseValue >= 0 AndAlso baseQty + n.Item1 > 0 Then
                            newCost = Math.Round((baseValue + n.Item2) / (baseQty + n.Item1), 2)
                        ElseIf n.Item1 > 0 Then
                            newCost = Math.Round(n.Item2 / n.Item1, 2)
                        End If
                        Using cmd = MakeCmd(cn, tx, "UPDATE dbo.Products SET StockQty = StockQty + @d, CostPrice = @c WHERE ProductId = @p",
                                            {P("@d", n.Item1 - o.Item1), P("@c", newCost), P("@p", pid)})
                            cmd.ExecuteNonQuery()
                        End Using

                        If rollsChange Then
                            Using cmd = MakeCmd(cn, tx, "DELETE FROM dbo.ProductRolls WHERE ProductId = @p AND Source = 'PURCHASE' AND SourceNo = @no",
                                                {P("@p", pid), P("@no", no)})
                                cmd.ExecuteNonQuery()
                            End Using
                            For Each ln In doc.Lines.Where(Function(l) doc.AddsStock AndAlso l.ProductId.Value = pid AndAlso l.Qty > 0)
                                ApplyRolls(cn, tx, pid, ln.Pks, ln.QtyPerPack, ln.Qty, ln.Lengths, isIn:=True, source:="PURCHASE", sourceNo:=no)
                            Next
                        End If
                    Next

                    ' Header and lines
                    Using cmd = MakeCmd(cn, tx,
                        "UPDATE dbo.Purchases SET PurchaseDate = @date, PurchaseType = @type, SupplierId = @sup, SupplierTitle = @title,
                                BillNo = @bill, Remarks = @remarks, TotalPks = @pks, TotalQty = @qty, GrossTotal = @gross, Discount = @disc,
                                Expenses = @exp, Payable = @pay, AddsStock = @adds, EditedBy = @user, EditedAt = SYSDATETIME()
                         WHERE PurchaseNo = @no;
                         DELETE FROM dbo.PurchaseLines WHERE PurchaseNo = @no;", {
                        P("@no", no), P("@date", doc.InvoiceDate.Date), P("@type", doc.SaleType), P("@sup", doc.AccountId),
                        P("@title", NullIfEmpty(doc.AccountTitle)), P("@bill", NullIfEmpty(doc.RefNo)), P("@remarks", NullIfEmpty(doc.Remarks)),
                        P("@pks", doc.TotalPks), P("@qty", doc.TotalQty), P("@gross", doc.GrossTotal), P("@disc", doc.Discount),
                        P("@exp", doc.Expenses), P("@pay", doc.Payable), P("@adds", doc.AddsStock), P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using
                    Dim lineNum = 0
                    For Each ln In doc.Lines
                        lineNum += 1
                        Dim unitCost = If(ln.Qty = 0, 0D, Math.Round(ln.Value * factor / ln.Qty, 4))
                        Using cmd = MakeCmd(cn, tx,
                            $"INSERT INTO dbo.PurchaseLines (PurchaseNo, LineNum, {LineCols}, UnitCost, SaleRate)
                              VALUES (@no, @line, @pid, @code, @desc, @unit, @pks, @qp, @qty, @rate, @disc, @value, @lengths, @cost, @sale)", {
                            P("@no", no), P("@line", lineNum), P("@pid", ln.ProductId), P("@code", NullIfEmpty(ln.Code)),
                            P("@desc", ln.Description), P("@unit", ln.Unit), P("@pks", ln.Pks), P("@qp", ln.QtyPerPack),
                            P("@qty", ln.Qty), P("@rate", ln.Rate), P("@disc", ln.DiscPct), P("@value", ln.Value),
                            P("@lengths", NullIfEmpty(ln.Lengths)), P("@cost", unitCost), P("@sale", ln.SaleRate)})
                            cmd.ExecuteNonQuery()
                        End Using
                        If ln.SaleRate.HasValue AndAlso ln.SaleRate.Value > 0 Then
                            Using cmd = MakeCmd(cn, tx, "UPDATE dbo.Products SET Rate = @r WHERE ProductId = @pid",
                                                {P("@r", ln.SaleRate.Value), P("@pid", ln.ProductId.Value)})
                                cmd.ExecuteNonQuery()
                            End Using
                        End If
                    Next

                    tx.Commit()
                    doc.DocNo = no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Sub

#End Region

#Region "Salesman report"

    ''' <summary>SM code used in the report for invoices without a salesman.</summary>
    Public Const NoSalesman As Integer = -1

    ''' <summary>
    ''' Per salesman for the period: invoices, sales (after bill discount, without expenses), returns made against
    ''' their sales, net sales, net quantity, average invoice and commission at the salesman's Commission %.
    ''' Active salesmen without sales are listed too.
    ''' </summary>
    Public Function SalesmanReport(fromDate As Date, toDate As Date) As DataTable
        Return Table(
            "WITH s AS (SELECT ISNULL(SmCode, -1) AS SmCode, COUNT(*) AS Inv, SUM(GrossTotal - Discount) AS Sales, SUM(TotalQty) AS Qty
                        FROM dbo.SalesInvoices WHERE InvoiceDate BETWEEN @from AND @to GROUP BY ISNULL(SmCode, -1)),
                  r AS (SELECT ISNULL(SmCode, -1) AS SmCode, COUNT(*) AS Ret, SUM(GrossTotal - Discount) AS RetValue, SUM(TotalQty) AS Qty
                        FROM dbo.SalesReturns WHERE ReturnDate BETWEEN @from AND @to GROUP BY ISNULL(SmCode, -1)),
                  k AS (SELECT SmCode FROM s UNION SELECT SmCode FROM r UNION SELECT SmCode FROM dbo.Salesmen WHERE IsActive = 1)
             SELECT k.SmCode AS [SM Code],
                    CASE WHEN k.SmCode = -1 THEN '(No salesman)' ELSE ISNULL(m.Name, '(deleted)') END AS [Salesman],
                    ISNULL(s.Inv, 0) AS [Invoices],
                    CAST(ISNULL(s.Sales, 0) AS DECIMAL(18,2)) AS [Sales],
                    ISNULL(r.Ret, 0) AS [Returns],
                    CAST(ISNULL(r.RetValue, 0) AS DECIMAL(18,2)) AS [Return Value],
                    CAST(ISNULL(s.Sales, 0) - ISNULL(r.RetValue, 0) AS DECIMAL(18,2)) AS [Net Sales],
                    CAST(ISNULL(s.Qty, 0) - ISNULL(r.Qty, 0) AS DECIMAL(18,3)) AS [Net Qty],
                    CAST(CASE WHEN ISNULL(s.Inv, 0) = 0 THEN 0 ELSE s.Sales / s.Inv END AS DECIMAL(18,2)) AS [Avg Invoice],
                    CAST(ISNULL(m.CommissionPct, 0) AS DECIMAL(5,2)) AS [Comm %],
                    CAST(ROUND((ISNULL(s.Sales, 0) - ISNULL(r.RetValue, 0)) * ISNULL(m.CommissionPct, 0) / 100, 2) AS DECIMAL(18,2)) AS [Commission]
             FROM k
             LEFT JOIN s ON s.SmCode = k.SmCode
             LEFT JOIN r ON r.SmCode = k.SmCode
             LEFT JOIN dbo.Salesmen m ON m.SmCode = k.SmCode
             ORDER BY [Net Sales] DESC, k.SmCode",
            P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Invoices (+) and returns (−) of one salesman in the period; smCode = NoSalesman for invoices without one.</summary>
    Public Function SalesmanDocuments(smCode As Integer, fromDate As Date, toDate As Date) As DataTable
        Return Table(
            "SELECT [Date], [Type], [No], [Mode], [Customer], [Qty], [Amount] FROM (
                SELECT InvoiceDate AS [Date], 'SALE' AS [Type], InvoiceNo AS [No], SaleType AS [Mode],
                       ISNULL(AccountTitle, '') AS [Customer], TotalQty AS [Qty], GrossTotal - Discount AS [Amount], 1 AS Ord
                  FROM dbo.SalesInvoices WHERE ISNULL(SmCode, -1) = @sm AND InvoiceDate BETWEEN @from AND @to
                UNION ALL
                SELECT ReturnDate, 'RETURN', ReturnNo, SaleType, ISNULL(AccountTitle, ''), -TotalQty, -(GrossTotal - Discount), 2
                  FROM dbo.SalesReturns WHERE ISNULL(SmCode, -1) = @sm AND ReturnDate BETWEEN @from AND @to
             ) t ORDER BY [Date], Ord, [No]",
            P("@sm", smCode), P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

#End Region

#Region "Product maintenance"

    ''' <summary>Escapes LIKE wildcards in user input.</summary>
    Private Function LikeEscape(s As String) As String
        Return s.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]")
    End Function

    ''' <summary>Products for the Products screen: search by code / barcode start or name (words in order), unit, inactive too.</summary>
    Public Function ProductTable(search As String, unit As String, includeInactive As Boolean) As DataTable
        Dim q = LikeEscape(If(search, "").Trim())
        Return Table(
            "SELECT p.ProductId AS [ID], p.Code AS [Code], ISNULL(p.Barcode, '') AS [Barcode], p.Description AS [Description],
                    p.Unit AS [Unit], p.ThanMtr AS [THAN/MTR], p.CostPrice AS [Cost], p.Rate AS [Rate],
                    CAST(CASE WHEN p.CostPrice > 0 THEN (p.Rate - p.CostPrice) * 100 / p.CostPrice END AS DECIMAL(9,1)) AS [Margin %],
                    p.StockQty AS [Stock Qty],
                    CASE WHEN p.TrackRolls = 1 THEN CAST(ISNULL(r.FullRolls, 0) AS NVARCHAR(10)) ELSE '' END AS [Than],
                    CASE WHEN p.TrackRolls = 1 AND ISNULL(r.CutPieces, 0) > 0 THEN CAST(r.CutPieces AS NVARCHAR(10)) ELSE '' END AS [Cut],
                    p.IsActive AS [Active]
             FROM dbo.Products p
             LEFT JOIN (SELECT ProductId,
                               SUM(CASE WHEN IsPiece = 0 AND Remaining = Length THEN 1 ELSE 0 END) AS FullRolls,
                               SUM(CASE WHEN IsPiece = 1 OR Remaining < Length THEN 1 ELSE 0 END) AS CutPieces
                        FROM dbo.ProductRolls WHERE Remaining > 0 GROUP BY ProductId) r ON r.ProductId = p.ProductId
             WHERE (@all = 1 OR p.IsActive = 1)
               AND (@unit = 'ALL' OR p.Unit = @unit)
               AND (@q = '' OR p.Code LIKE @q + '%' OR p.Barcode LIKE @q + '%' OR p.Description LIKE '%' + REPLACE(@q, ' ', '%') + '%')
             ORDER BY p.Description",
            P("@all", If(includeInactive, 1, 0)), P("@unit", If(String.IsNullOrEmpty(unit), "ALL", unit)), P("@q", q))
    End Function

    ''' <summary>One product, active or not; Nothing if it does not exist.</summary>
    Public Function GetProduct(id As Integer) As ProductInfo
        Dim dt = Table(ProductSelect("p.ProductId = @id"), P("@id", id))
        Return If(dt.Rows.Count = 0, Nothing, ReadProduct(dt.Rows(0)))
    End Function

    ''' <summary>Highest numeric code + 1 (codes with letters are ignored); "1001" for the first product.</summary>
    Public Function NextProductCode() As String
        Dim v = Scalar("SELECT MAX(CASE WHEN Code NOT LIKE '%[^0-9]%' AND LEN(Code) BETWEEN 1 AND 15
                                        THEN CAST(Code AS BIGINT) END) FROM dbo.Products")
        Dim n = If(v Is Nothing, 1001L, CLng(v) + 1)
        ' A code may not be another product's barcode (scanning would be ambiguous)
        Dim used = UsedNumbers()
        While used.Contains(n.ToString())
            n += 1
        End While
        Return n.ToString()
    End Function

    ''' <summary>Every code and barcode in use.</summary>
    Private Function UsedNumbers() As HashSet(Of String)
        Return New HashSet(Of String)(
            Table("SELECT Code AS N FROM dbo.Products UNION SELECT Barcode FROM dbo.Products WHERE Barcode IS NOT NULL").
                AsEnumerable().Select(Function(r) CStr(r("N")).Trim()), StringComparer.OrdinalIgnoreCase)
    End Function

    ''' <summary>
    ''' A new barcode number for a product, printed on its label and scanned at the counter.
    ''' 4 digits: the product's own code when that is a free 4-digit number (one number to remember), otherwise the next
    ''' free 4-digit number. 6 digits: the next free number from 100001. Never a number used as another code or barcode.
    ''' </summary>
    Public Function NewBarcode(digits As Integer, Optional productCode As String = Nothing, Optional used As HashSet(Of String) = Nothing) As String
        If digits <> 4 Then digits = 6
        If used Is Nothing Then used = UsedNumbers()
        Dim code = If(productCode, "").Trim()
        If digits = 4 AndAlso code.Length = 4 AndAlso code.All(Function(ch) Char.IsDigit(ch)) AndAlso code(0) <> "0"c AndAlso
           CInt(Scalar("SELECT COUNT(*) FROM dbo.Products WHERE Barcode = @c", P("@c", code))) = 0 Then
            Return code
        End If
        Dim lo = If(digits = 4, 1001, 100001), hi = If(digits = 4, 9999, 999999)
        Dim maxUsed = Scalar($"SELECT MAX(CAST(Barcode AS INT)) FROM dbo.Products
                               WHERE LEN(Barcode) = {digits} AND Barcode NOT LIKE '%[^0-9]%'")
        Dim start = If(maxUsed Is Nothing, lo, Math.Max(lo, CInt(maxUsed) + 1))
        For Each n In Enumerable.Range(start, hi - start + 1).Concat(Enumerable.Range(lo, start - lo))
            Dim s = n.ToString()
            If Not used.Contains(s) AndAlso s <> code Then Return s
        Next
        Throw New InvalidOperationException($"All {digits}-digit barcode numbers are used. Choose 6 digits in Barcode Labels.")
    End Function

    ''' <summary>Gives a barcode to every product that has none. Returns how many got one.</summary>
    Public Function FillMissingBarcodes(digits As Integer) As Integer
        Dim used = UsedNumbers()
        Dim count = 0
        For Each r As DataRow In Table("SELECT ProductId, Code FROM dbo.Products WHERE Barcode IS NULL ORDER BY ProductId").Rows
            Dim bc = NewBarcode(digits, CStr(r("Code")), used)
            Exec("UPDATE dbo.Products SET Barcode = @b WHERE ProductId = @id", P("@b", bc), P("@id", r("ProductId")))
            used.Add(bc)
            count += 1
        Next
        Return count
    End Function

    ''' <summary>
    ''' Checks a product against all others. Errors: code already used, barcode already used, or a code/barcode that equals
    ''' another product's barcode/code (scanning would be ambiguous). Warning: another product with the same name.
    ''' </summary>
    Public Function ProductConflicts(id As Integer, code As String, barcode As String, description As String) As (Errors As List(Of String), Warnings As List(Of String))
        Dim errors As New List(Of String)(), warnings As New List(Of String)()
        Dim c = If(code, "").Trim(), b = If(barcode, "").Trim(), d = If(description, "").Trim()
        Dim dt = Table("SELECT Code, ISNULL(Barcode, '') AS Barcode, Description, IsActive FROM dbo.Products
                        WHERE ProductId <> @id
                          AND (Code = @c OR Barcode = @c OR (@b <> '' AND (Barcode = @b OR Code = @b)) OR Description = @d)",
                       P("@id", id), P("@c", c), P("@b", b), P("@d", d))
        Const ic = StringComparison.OrdinalIgnoreCase
        For Each r As DataRow In dt.Rows
            Dim other = $"""{r("Description")}"" (code {r("Code")}{If(CBool(r("IsActive")), "", ", inactive")})"
            If String.Equals(CStr(r("Code")), c, ic) Then errors.Add($"Code {c} is already used by {other}.")
            If String.Equals(CStr(r("Barcode")), c, ic) Then errors.Add($"Code {c} is the barcode of {other}.")
            If b <> "" AndAlso String.Equals(CStr(r("Barcode")), b, ic) Then errors.Add($"Barcode {b} is already on {other}.")
            If b <> "" AndAlso String.Equals(CStr(r("Code")), b, ic) Then errors.Add($"Barcode {b} is the code of {other}.")
            If String.Equals(CStr(r("Description")), d, ic) Then warnings.Add($"Another product has the same name: {other}.")
        Next
        Return (errors, warnings)
    End Function

    ''' <summary>
    ''' Adds (Id = 0, with opening stock) or updates a product and returns its id. Updating never changes stock:
    ''' stock moves through purchases, sales and returns.
    ''' </summary>
    ''' <param name="openingThans">Fabric only, new products: the thans in the shop in bill notation ("8x28+42");
    ''' their total is added to openingStock.</param>
    Public Function SaveProduct(prod As ProductInfo, Optional openingStock As Decimal = 0D, Optional openingThans As String = Nothing) As Integer
        Try
            If prod.Id = 0 Then
                ' Every new product gets a barcode for its label
                If String.IsNullOrWhiteSpace(prod.Barcode) Then prod.Barcode = NewBarcode(ShopProfile.BarcodeDigits, prod.Code)
                Dim thans = If(prod.TrackRolls, FabricLengths.Parse(openingThans), Nothing)
                If thans Is Nothing Then thans = New List(Of Decimal)()
                Dim id = CInt(Scalar(
                    "INSERT INTO dbo.Products (Code, Barcode, Description, Unit, ThanMtr, CostPrice, Rate, StockQty, IsActive, TrackRolls, OpeningQty)
                     OUTPUT INSERTED.ProductId
                     VALUES (@code, @bc, @desc, @unit, @tm, @cost, @rate, @stock, @active, @rolls, @stock)",
                    P("@code", prod.Code.Trim()), P("@bc", NullIfEmpty(prod.Barcode)), P("@desc", prod.Description.Trim()), P("@unit", prod.Unit),
                    P("@tm", prod.ThanMtr), P("@cost", prod.CostPrice), P("@rate", prod.Rate), P("@stock", openingStock + thans.Sum()),
                    P("@active", prod.IsActive), P("@rolls", prod.TrackRolls)))
                For Each length In thans
                    Exec("INSERT INTO dbo.ProductRolls (ProductId, Length, Remaining, Source) VALUES (@p, @len, @len, 'OPENING')",
                         P("@p", id), P("@len", length))
                Next
                SetStockAlert(id, prod.AlertQty, prod.AlertThans)
                Return id
            End If
            Exec("UPDATE dbo.Products SET Code = @code, Barcode = @bc, Description = @desc, Unit = @unit, ThanMtr = @tm,
                         CostPrice = @cost, Rate = @rate, IsActive = @active, TrackRolls = @rolls
                  WHERE ProductId = @id",
                 P("@code", prod.Code.Trim()), P("@bc", NullIfEmpty(prod.Barcode)), P("@desc", prod.Description.Trim()), P("@unit", prod.Unit),
                 P("@tm", prod.ThanMtr), P("@cost", prod.CostPrice), P("@rate", prod.Rate), P("@active", prod.IsActive),
                 P("@rolls", prod.TrackRolls), P("@id", prod.Id))
            SetStockAlert(prod.Id, prod.AlertQty, prod.AlertThans)
            Return prod.Id
        Catch ex As SqlException When ex.Number = 2601 OrElse ex.Number = 2627
            Throw New InvalidOperationException("The code or barcode is already used by another product.", ex)
        End Try
    End Function

    ''' <summary>
    ''' Stock alert of a product: at this quantity (meters / pieces) or less, and / or (fabric) at this many thans or fewer.
    ''' Nothing = no alert of that kind. A changed level shows its alert again.
    ''' </summary>
    Public Sub SetStockAlert(id As Integer, alertQty As Decimal?, Optional alertThans As Integer? = Nothing)
        Exec("UPDATE dbo.Products SET AlertSeen = CASE WHEN ISNULL(AlertQty, -1) = ISNULL(@a, -1) AND ISNULL(AlertThans, -1) = ISNULL(@t, -1)
                                                 THEN AlertSeen ELSE 0 END, AlertQty = @a, AlertThans = @t
              WHERE ProductId = @id",
             New SqlParameter("@a", SqlDbType.Decimal) With {.Precision = 18, .Scale = 3, .Value = If(alertQty.HasValue, CObj(alertQty.Value), DBNull.Value)},
             New SqlParameter("@t", SqlDbType.Int) With {.Value = If(alertThans.HasValue, CObj(alertThans.Value), DBNull.Value)},
             P("@id", id))
    End Sub

    Public Sub SetProductActive(id As Integer, active As Boolean)
        Exec("UPDATE dbo.Products SET IsActive = @a WHERE ProductId = @id", P("@a", active), P("@id", id))
    End Sub

#End Region

#Region "Stock adjustments"

    Public ReadOnly AdjustmentReasons As String() = {
        "Count correction", "Damaged", "Lost / Theft", "Found", "Sample / Gift", "Own use", "Opening stock", "Other"}

    Public Function NextAdjustmentNo() As Integer
        Return CInt(Scalar("SELECT ISNULL(MAX(AdjNo), 0) + 1 FROM dbo.StockAdjustments"))
    End Function

    ''' <summary>
    ''' Saves an adjustment and changes stock by each line's QtyChange (+ in, − out). Stock before/after are taken
    ''' from the database at save time (rows locked), so they are exact even if sales happened meanwhile.
    ''' Lines get StockBefore / StockAfter / CostPrice filled in. Returns the adjustment number.
    ''' </summary>
    Public Function SaveAdjustment(adjDate As Date, remarks As String, lines As List(Of AdjustmentLine)) As Integer
        If lines Is Nothing OrElse lines.Count = 0 Then Throw New InvalidOperationException("The adjustment has no lines.")
        If lines.Any(Function(l) l.QtyChange = 0) Then Throw New InvalidOperationException("A line has no quantity change.")
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(AdjNo), 0) + 1 FROM dbo.StockAdjustments WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using
                    Using cmd = MakeCmd(cn, tx, "INSERT INTO dbo.StockAdjustments (AdjNo, AdjDate, Remarks, CreatedBy) VALUES (@no, @d, @r, @u)",
                                        {P("@no", no), P("@d", adjDate.Date), P("@r", NullIfEmpty(remarks)), P("@u", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using

                    Dim lineNum = 0
                    For Each ln In lines
                        lineNum += 1
                        Using cmd = MakeCmd(cn, tx, "SELECT StockQty, CostPrice FROM dbo.Products WITH (UPDLOCK) WHERE ProductId = @id",
                                            {P("@id", ln.ProductId)})
                            Using rd = cmd.ExecuteReader()
                                If Not rd.Read() Then Throw New InvalidOperationException($"Product ""{ln.Description}"" no longer exists.")
                                ln.StockBefore = rd.GetDecimal(0)
                                ln.CostPrice = rd.GetDecimal(1)
                            End Using
                        End Using
                        ln.StockAfter = ln.StockBefore + ln.QtyChange
                        Using cmd = MakeCmd(cn, tx,
                            "INSERT INTO dbo.StockAdjustmentLines (AdjNo, LineNum, ProductId, Code, Description, Unit, StockBefore, QtyChange, StockAfter, Reason, CostPrice)
                             VALUES (@no, @line, @pid, @code, @desc, @unit, @before, @chg, @after, @reason, @cost)", {
                            P("@no", no), P("@line", lineNum), P("@pid", ln.ProductId), P("@code", NullIfEmpty(ln.Code)),
                            P("@desc", ln.Description), P("@unit", ln.Unit), P("@before", ln.StockBefore), P("@chg", ln.QtyChange),
                            P("@after", ln.StockAfter), P("@reason", ln.Reason), P("@cost", ln.CostPrice)})
                            cmd.ExecuteNonQuery()
                        End Using
                        Using cmd = MakeCmd(cn, tx, "UPDATE dbo.Products SET StockQty = StockQty + @chg WHERE ProductId = @id",
                                            {P("@chg", ln.QtyChange), P("@id", ln.ProductId)})
                            cmd.ExecuteNonQuery()
                        End Using
                        ' Fabric: found meters become a cut piece; damaged / lost meters are cut from the thans
                        ApplyRolls(cn, tx, ln.ProductId, 0D, 0D, Math.Abs(ln.QtyChange), Nothing,
                                   isIn:=ln.QtyChange > 0, source:="ADJUSTMENT", sourceNo:=no)
                    Next

                    tx.Commit()
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    Public Function AdjustmentList(fromDate As Date, toDate As Date) As DataTable
        Return Table("SELECT a.AdjNo AS [Adj. No], a.AdjDate AS [Date],
                             (SELECT COUNT(*) FROM dbo.StockAdjustmentLines l WHERE l.AdjNo = a.AdjNo) AS [Lines],
                             CAST(ISNULL((SELECT SUM(l.QtyChange * l.CostPrice) FROM dbo.StockAdjustmentLines l
                                          WHERE l.AdjNo = a.AdjNo AND l.QtyChange > 0), 0) AS DECIMAL(18,2)) AS [Value In],
                             CAST(ISNULL((SELECT -SUM(l.QtyChange * l.CostPrice) FROM dbo.StockAdjustmentLines l
                                          WHERE l.AdjNo = a.AdjNo AND l.QtyChange < 0), 0) AS DECIMAL(18,2)) AS [Value Out],
                             ISNULL(a.Remarks, '') AS [Remarks], a.CreatedBy AS [User], a.CreatedAt AS [Saved At]
                      FROM dbo.StockAdjustments a
                      WHERE a.AdjDate BETWEEN @from AND @to
                      ORDER BY a.AdjNo DESC", P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    Public Function AdjustmentLines(adjNo As Integer) As DataTable
        Return Table("SELECT LineNum AS [#], ISNULL(Code, '') AS [Code], Description AS [Description], Unit AS [Unit],
                             StockBefore AS [Before], QtyChange AS [Change], StockAfter AS [After], Reason AS [Reason],
                             CostPrice AS [Cost], CAST(QtyChange * CostPrice AS DECIMAL(18,2)) AS [Value]
                      FROM dbo.StockAdjustmentLines WHERE AdjNo = @no ORDER BY LineNum", P("@no", adjNo))
    End Function

#End Region

#Region "Tokens"

    ''' <summary>Token numbers start from 1 every day.</summary>
    Public Function NextTokenNo(tokenDate As Date) As Integer
        Return CInt(Scalar("SELECT ISNULL(MAX(TokenNo), 0) + 1 FROM dbo.Tokens WHERE TokenDate = @d", P("@d", tokenDate.Date)))
    End Function

    ''' <summary>Issues the next token of the day and returns its number.</summary>
    Public Function IssueToken(tokenDate As Date, customer As String, phone As String, invoiceNo As Integer?,
                               readyBy As Date?, notes As String) As Integer
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(TokenNo), 0) + 1 FROM dbo.Tokens WITH (UPDLOCK, HOLDLOCK) WHERE TokenDate = @d",
                                        {P("@d", tokenDate.Date)})
                        no = CInt(cmd.ExecuteScalar())
                    End Using
                    Using cmd = MakeCmd(cn, tx,
                        "INSERT INTO dbo.Tokens (TokenDate, TokenNo, CustomerName, Phone, InvoiceNo, ReadyBy, Notes, CreatedBy)
                         VALUES (@d, @no, @cust, @phone, @inv, @ready, @notes, @user)", {
                        P("@d", tokenDate.Date), P("@no", no), P("@cust", NullIfEmpty(customer)), P("@phone", NullIfEmpty(phone)),
                        P("@inv", invoiceNo), P("@ready", If(readyBy.HasValue, CObj(readyBy.Value.Date), Nothing)),
                        P("@notes", NullIfEmpty(notes)), P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using
                    tx.Commit()
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    ''' <summary>Tokens of one day; pendingOnly hides delivered ones.</summary>
    Public Function TokenList(tokenDate As Date, pendingOnly As Boolean) As DataTable
        Return Table("SELECT TokenId AS [ID], TokenNo AS [Token], CAST(CreatedAt AS TIME(0)) AS [Time],
                             ISNULL(CustomerName, '') AS [Customer], ISNULL(Phone, '') AS [Phone],
                             ISNULL(CAST(InvoiceNo AS NVARCHAR(20)), '') AS [Invoice], ReadyBy AS [Ready By],
                             ISNULL(Notes, '') AS [Notes], Status AS [Status], DeliveredAt AS [Delivered At]
                      FROM dbo.Tokens WHERE TokenDate = @d AND (@pending = 0 OR Status = 'ISSUED')
                      ORDER BY TokenNo", P("@d", tokenDate.Date), P("@pending", If(pendingOnly, 1, 0)))
    End Function

    Public Function MarkTokenDelivered(tokenId As Integer) As Boolean
        Return Exec("UPDATE dbo.Tokens SET Status = 'DELIVERED', DeliveredAt = SYSDATETIME() WHERE TokenId = @id AND Status = 'ISSUED'",
                    P("@id", tokenId)) = 1
    End Function

#End Region

#Region "Promises"

    ''' <summary>Which promises to list.</summary>
    Public Enum PromiseFilter
        Open = 0
        DueToday = 1
        Overdue = 2
        Kept = 3
        Broken = 4
        Cancelled = 5
        All = 6
    End Enum

    Public Function SavePromise(accountId As Integer, amount As Decimal, promiseDate As Date, dueDate As Date, remarks As String,
                                Optional invoiceNo As Integer? = Nothing) As Integer
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(PromiseNo), 0) + 1 FROM dbo.Promises WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using
                    Using cmd = MakeCmd(cn, tx,
                        "INSERT INTO dbo.Promises (PromiseNo, PromiseDate, AccountId, Amount, DueDate, Remarks, CreatedBy, InvoiceNo)
                         VALUES (@no, @pd, @acc, @amt, @due, @remarks, @user, @inv)", {
                        P("@no", no), P("@pd", promiseDate.Date), P("@acc", accountId), P("@amt", amount),
                        P("@due", dueDate.Date), P("@remarks", NullIfEmpty(remarks)), P("@user", AppConfig.CurrentUser),
                        P("@inv", invoiceNo)})
                        cmd.ExecuteNonQuery()
                    End Using
                    tx.Commit()
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    ''' <summary>
    ''' Promises with the customer's receipts since the promise was made, days late (open and past due) and current balance.
    ''' accountId 0 = all customers. billNo (0 = any): promises made for that bill, and those of the bill's customer.
    ''' </summary>
    Public Function PromiseList(filter As PromiseFilter, search As String, Optional accountId As Integer = 0,
                                Optional billNo As Integer = 0) As DataTable
        Return Table(
            "SELECT p.PromiseNo AS [No], p.PromiseDate AS [Promised On], c.Title AS [Account], ISNULL(c.Phone, '') AS [Mobile],
                    ISNULL(CAST(p.InvoiceNo AS NVARCHAR(20)), '') AS [Bill No], p.Amount AS [Amount],
                    p.DueDate AS [Due Date],
                    CASE WHEN p.Status = 'OPEN' AND p.DueDate < CAST(GETDATE() AS DATE)
                         THEN DATEDIFF(DAY, p.DueDate, CAST(GETDATE() AS DATE)) ELSE 0 END AS [Days Late],
                    CAST(ISNULL((SELECT SUM(r.Amount) FROM dbo.Receipts r
                                 WHERE r.AccountId = p.AccountId AND r.ReceiptDate >= p.PromiseDate), 0) AS DECIMAL(18,2)) AS [Received Since],
                    p.Status AS [Status], ISNULL(p.Remarks, '') AS [Remarks], p.ClosedAt AS [Closed On], p.CreatedBy AS [User]
             FROM dbo.Promises p JOIN dbo.Customers c ON c.AccountId = p.AccountId
             WHERE (@acc = 0 OR p.AccountId = @acc)
               AND (@q = '' OR c.Title LIKE '%' + @q + '%' OR c.Phone LIKE '%' + @q + '%')
               AND (@bill = 0 OR p.InvoiceNo = @bill
                    OR p.AccountId = (SELECT i.AccountId FROM dbo.SalesInvoices i WHERE i.InvoiceNo = @bill))
               AND (   (@f = 0 AND p.Status = 'OPEN')
                    OR (@f = 1 AND p.Status = 'OPEN' AND p.DueDate = CAST(GETDATE() AS DATE))
                    OR (@f = 2 AND p.Status = 'OPEN' AND p.DueDate < CAST(GETDATE() AS DATE))
                    OR (@f = 3 AND p.Status = 'KEPT') OR (@f = 4 AND p.Status = 'BROKEN')
                    OR (@f = 5 AND p.Status = 'CANCELLED') OR @f = 6)
             ORDER BY CASE WHEN p.Status = 'OPEN' THEN 0 ELSE 1 END, p.DueDate, p.PromiseNo",
            P("@acc", accountId), P("@q", If(search, "").Trim()), P("@f", CInt(filter)), P("@bill", billNo))
    End Function

    ''' <summary>The customer of a sales invoice (for finding a customer by bill number), or Nothing if there is no such bill.</summary>
    Public Function InvoiceCustomer(invoiceNo As Integer) As (AccountId As Integer?, Title As String, SaleType As String, Payable As Decimal, InvoiceDate As Date)?
        Dim dt = Table("SELECT AccountId, ISNULL(AccountTitle, '') AS Title, SaleType, Payable, InvoiceDate FROM dbo.SalesInvoices WHERE InvoiceNo = @no",
                       P("@no", invoiceNo))
        If dt.Rows.Count = 0 Then Return Nothing
        Dim r = dt.Rows(0)
        Return (If(r.IsNull("AccountId"), New Integer?(), CInt(r("AccountId"))), CStr(r("Title")), CStr(r("SaleType")),
                CDec(r("Payable")), CDate(r("InvoiceDate")))
    End Function

    ''' <summary>Closes an open promise as KEPT, BROKEN or CANCELLED.</summary>
    Public Function SetPromiseStatus(promiseNo As Integer, status As String) As Boolean
        If Not {"KEPT", "BROKEN", "CANCELLED"}.Contains(status) Then Throw New ArgumentException("Unknown status " & status)
        Return Exec("UPDATE dbo.Promises SET Status = @s, ClosedAt = SYSDATETIME() WHERE PromiseNo = @no AND Status = 'OPEN'",
                    P("@s", status), P("@no", promiseNo)) = 1
    End Function

    ''' <summary>Open promises due today and overdue (for the status bar).</summary>
    Public Function PromisesDue() As (DueToday As Integer, Overdue As Integer)
        Dim dt = Table("SELECT SUM(CASE WHEN DueDate = CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END) AS DueToday,
                               SUM(CASE WHEN DueDate < CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END) AS Overdue
                        FROM dbo.Promises WHERE Status = 'OPEN'")
        Dim r = dt.Rows(0)
        Return (If(r.IsNull("DueToday"), 0, CInt(r("DueToday"))), If(r.IsNull("Overdue"), 0, CInt(r("Overdue"))))
    End Function

    ''' <summary>
    ''' A promise (pay-by date) is kept by itself when the customer has paid: received at least the promised amount since
    ''' the promise was made, or owes nothing any more. Returns how many were closed.
    ''' </summary>
    Public Function AutoClosePaidPromises() As Integer
        Return Exec("
            UPDATE p SET Status = 'KEPT', ClosedAt = SYSDATETIME(),
                         Remarks = LEFT(ISNULL(p.Remarks + ' · ', '') + 'paid (closed automatically)', 500)
            FROM dbo.Promises p JOIN dbo.Customers c ON c.AccountId = p.AccountId
            WHERE p.Status = 'OPEN'
              AND (   ISNULL((SELECT SUM(r.Amount) FROM dbo.Receipts r WHERE r.AccountId = p.AccountId AND r.ReceiptDate >= p.PromiseDate), 0) >= p.Amount
                   OR c.OpeningBalance
                      + ISNULL((SELECT SUM(Payable) FROM dbo.SalesInvoices WHERE AccountId = c.AccountId AND SaleType = 'CREDIT'), 0)
                      - ISNULL((SELECT SUM(Payable) FROM dbo.SalesReturns  WHERE AccountId = c.AccountId AND SaleType = 'CREDIT'), 0)
                      - ISNULL((SELECT SUM(Amount)  FROM dbo.Receipts      WHERE AccountId = c.AccountId), 0) <= 0)")
    End Function

#End Region

#Region "Alerts"

    ''' <summary>
    ''' Alerts to show now: products at or below their stock alert level, and customers who did not pay by their pay-by
    ''' date (due today or late). Paid promises are closed first, and stock alerts of refilled products are switched on again.
    ''' Alerts the user closed (✕) are not included.
    ''' </summary>
    Public Function ActiveAlerts() As List(Of AlertItem)
        AutoClosePaidPromises()
        ' Thans in the shop = rolls not used up (whole or opened); loose cut pieces are not thans
        Const lowSql = "((p.AlertQty IS NOT NULL AND p.StockQty <= p.AlertQty) OR
                         (p.AlertThans IS NOT NULL AND p.TrackRolls = 1 AND
                          (SELECT COUNT(*) FROM dbo.ProductRolls x WHERE x.ProductId = p.ProductId AND x.IsPiece = 0 AND x.Remaining > 0) <= p.AlertThans))"
        Exec($"UPDATE p SET AlertSeen = 0 FROM dbo.Products p WHERE p.AlertSeen = 1 AND NOT {lowSql}")
        Dim list As New List(Of AlertItem)()
        For Each r As DataRow In Table($"SELECT p.ProductId, p.Code, p.Description, p.Unit, p.StockQty, p.AlertQty, p.AlertThans, p.TrackRolls,
                                               (SELECT COUNT(*) FROM dbo.ProductRolls x WHERE x.ProductId = p.ProductId AND x.IsPiece = 0 AND x.Remaining > 0) AS Thans
                                        FROM dbo.Products p
                                        WHERE p.IsActive = 1 AND p.AlertSeen = 0 AND {lowSql}
                                        ORDER BY p.StockQty, p.Description").Rows
            Dim stock = CDec(r("StockQty"))
            Dim unit = If(CBool(r("TrackRolls")) AndAlso CStr(r("Unit")) <> "GAZ", "m", CStr(r("Unit")))
            Dim thanPart = If(CBool(r("TrackRolls")), $"{r("Thans")} than / ", "")
            Dim level As New List(Of String)()
            If Not r.IsNull("AlertThans") Then level.Add($"{r("AlertThans")} than")
            If Not r.IsNull("AlertQty") Then level.Add($"{Ui.Qty(CDec(r("AlertQty")))} {unit}")
            list.Add(New AlertItem With {
                .Kind = AlertItem.StockKind, .Id = CInt(r("ProductId")),
                .Text = If(stock <= 0, $"OUT OF STOCK: {r("Description")} ({r("Code")})",
                           $"Low stock: {r("Description")} ({r("Code")}) — only {thanPart}{Ui.Qty(stock)} {unit} left (alert at {String.Join(" or ", level)})")})
        Next
        For Each r As DataRow In Table("
                SELECT p.PromiseNo, c.Title, ISNULL(c.Phone, '') AS Phone, p.Amount, p.DueDate, p.InvoiceNo,
                       DATEDIFF(DAY, p.DueDate, CAST(GETDATE() AS DATE)) AS Late
                FROM dbo.Promises p JOIN dbo.Customers c ON c.AccountId = p.AccountId
                WHERE p.Status = 'OPEN' AND p.AlertSeen = 0 AND p.DueDate <= CAST(GETDATE() AS DATE)
                ORDER BY p.DueDate, p.PromiseNo").Rows
            Dim late = CInt(r("Late"))
            Dim who = CStr(r("Title")) & If(CStr(r("Phone")) = "", "", $" ({r("Phone")})")
            Dim bill = If(r.IsNull("InvoiceNo"), "", $", bill {r("InvoiceNo")}")
            list.Add(New AlertItem With {
                .Kind = AlertItem.PaymentKind, .Id = CInt(r("PromiseNo")),
                .Text = If(late = 0, $"Payment due TODAY: {who} — {Ui.Money(CDec(r("Amount")))}{bill}",
                           $"Payment NOT received: {who} — {Ui.Money(CDec(r("Amount")))} was due {CDate(r("DueDate")):dd-MM-yyyy} ({late} day(s) late){bill}")})
        Next
        Return list
    End Function

    ''' <summary>The user closed an alert (✕): it is not shown again.</summary>
    Public Sub DismissAlert(kind As String, id As Integer)
        If kind = AlertItem.StockKind Then
            Exec("UPDATE dbo.Products SET AlertSeen = 1 WHERE ProductId = @id", P("@id", id))
        Else
            Exec("UPDATE dbo.Promises SET AlertSeen = 1 WHERE PromiseNo = @id", P("@id", id))
        End If
    End Sub

    ''' <summary>
    ''' Stock Analysis: the whole story of one product (all time) — what came in (old stock, purchases), what went out
    ''' (sold as meters / whole thans, returned to suppliers), and what is left (thans and cut pieces).
    ''' </summary>
    Public Function ProductStory(productId As Integer) As ProductStoryInfo
        Dim r = Table("
            SELECT p.StockQty, p.Unit, p.TrackRolls,
              ISNULL((SELECT SUM(l.Qty) FROM dbo.PurchaseLines l JOIN dbo.Purchases h ON h.PurchaseNo = l.PurchaseNo
                      WHERE l.ProductId = p.ProductId AND h.AddsStock = 1), 0) AS PurQty,
              ISNULL((SELECT SUM(l.Qty) FROM dbo.PurchaseReturnLines l WHERE l.ProductId = p.ProductId), 0) AS PurRetQty,
              ISNULL((SELECT SUM(l.Qty) FROM dbo.SalesInvoiceLines l WHERE l.ProductId = p.ProductId), 0) AS SoldQty,
              ISNULL((SELECT SUM(l.Pks) FROM dbo.SalesInvoiceLines l WHERE l.ProductId = p.ProductId AND l.Pks > 0), 0) AS SoldThans,
              ISNULL((SELECT SUM(l.Qty) FROM dbo.SalesInvoiceLines l WHERE l.ProductId = p.ProductId AND l.Pks > 0), 0) AS SoldThanQty,
              ISNULL((SELECT SUM(l.Qty) FROM dbo.SalesReturnLines l WHERE l.ProductId = p.ProductId), 0) AS RetQty,
              ISNULL((SELECT SUM(l.QtyChange) FROM dbo.StockAdjustmentLines l WHERE l.ProductId = p.ProductId), 0) AS AdjQty,
              (SELECT COUNT(*) FROM dbo.ProductRolls x WHERE x.ProductId = p.ProductId AND x.Source = 'OPENING') AS OpenThans,
              (SELECT COUNT(*) FROM dbo.ProductRolls x WHERE x.ProductId = p.ProductId AND x.Source = 'PURCHASE' AND x.IsPiece = 0) AS PurThans,
              (SELECT COUNT(*) FROM dbo.ProductRolls x WHERE x.ProductId = p.ProductId AND x.IsPiece = 0 AND x.Remaining = x.Length AND x.Remaining > 0) AS FullLeft,
              (SELECT COUNT(*) FROM dbo.ProductRolls x WHERE x.ProductId = p.ProductId AND x.Remaining > 0 AND (x.IsPiece = 1 OR x.Remaining < x.Length)) AS CutLeft,
              ISNULL((SELECT SUM(x.Remaining) FROM dbo.ProductRolls x WHERE x.ProductId = p.ProductId AND x.Remaining > 0 AND (x.IsPiece = 1 OR x.Remaining < x.Length)), 0) AS CutLeftQty
            FROM dbo.Products p WHERE p.ProductId = @id", P("@id", productId)).Rows(0)
        Dim s As New ProductStoryInfo With {
            .Unit = CStr(r("Unit")), .IsFabric = CBool(r("TrackRolls")), .StockNow = CDec(r("StockQty")),
            .PurchasedQty = CDec(r("PurQty")), .ReturnedToSupplierQty = CDec(r("PurRetQty")),
            .SoldQty = CDec(r("SoldQty")), .SoldThans = CDec(r("SoldThans")), .SoldThanQty = CDec(r("SoldThanQty")),
            .CustomerReturnQty = CDec(r("RetQty")), .AdjustedQty = CDec(r("AdjQty")),
            .OpeningThans = CInt(r("OpenThans")), .PurchasedThans = CInt(r("PurThans")),
            .FullThansLeft = CInt(r("FullLeft")), .CutPiecesLeft = CInt(r("CutLeft")), .CutQtyLeft = CDec(r("CutLeftQty"))}
        ' Old stock = what is left now, worked back through everything that moved (always adds up)
        s.OpeningQty = s.StockNow - s.PurchasedQty + s.ReturnedToSupplierQty + s.SoldQty - s.CustomerReturnQty - s.AdjustedQty
        Return s
    End Function

#End Region

#Region "Cash book"

    ''' <summary>Suggested heads for manual cash entries (plus any head used before).</summary>
    Public ReadOnly DefaultCashHeads As String() = {
        "Opening Cash", "Owner Investment", "Owner Withdrawal", "Shop Expense", "Salary", "Rent", "Electricity",
        "Tea / Refreshment", "Transport", "Bank Deposit", "Bank Withdrawal", "Other"}

    Public Function CashHeads() As List(Of String)
        Dim used = Table("SELECT DISTINCT Head FROM dbo.CashEntries").AsEnumerable().Select(Function(r) CStr(r("Head")))
        Return DefaultCashHeads.Concat(used).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
    End Function

    Public Function SaveCashEntry(entryDate As Date, isIn As Boolean, head As String, amount As Decimal, remarks As String) As Integer
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(EntryNo), 0) + 1 FROM dbo.CashEntries WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using
                    Using cmd = MakeCmd(cn, tx,
                        "INSERT INTO dbo.CashEntries (EntryNo, EntryDate, Direction, Head, Amount, Remarks, CreatedBy)
                         VALUES (@no, @date, @dir, @head, @amt, @remarks, @user)", {
                        P("@no", no), P("@date", entryDate.Date), P("@dir", If(isIn, "IN", "OUT")), P("@head", head.Trim()),
                        P("@amt", amount), P("@remarks", NullIfEmpty(remarks)), P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using
                    tx.Commit()
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    Public Function DeleteCashEntry(entryNo As Integer) As Boolean
        Return Exec("DELETE FROM dbo.CashEntries WHERE EntryNo = @no", P("@no", entryNo)) = 1
    End Function

    ''' <summary>Cash movements between two dates in the order they happened, plus the cash in hand before the first day.</summary>
    Public Function CashBook(fromDate As Date, toDate As Date, ByRef opening As Decimal) As DataTable
        opening = CDec(If(Scalar("SELECT SUM(CashIn - CashOut) FROM dbo.vCashMovements WHERE TxnDate < @from",
                                 P("@from", fromDate.Date)), 0D))
        Return Table("SELECT TxnDate, TxnType, DocNo, Details, CashIn, CashOut FROM dbo.vCashMovements
                      WHERE TxnDate BETWEEN @from AND @to
                      ORDER BY TxnDate, CreatedAt, Ord, DocNo",
                     P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Cash in / out per type of movement in the period.</summary>
    Public Function CashSummary(fromDate As Date, toDate As Date) As DataTable
        Return Table("SELECT TxnType AS [Type], SUM(CashIn) AS [Cash In], SUM(CashOut) AS [Cash Out]
                      FROM dbo.vCashMovements WHERE TxnDate BETWEEN @from AND @to
                      GROUP BY TxnType, Ord ORDER BY Ord",
                     P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Receipts and supplier payments made by bank / cheque / online (not in the cash book).</summary>
    Public Function NonCashTotals(fromDate As Date, toDate As Date) As (Received As Decimal, Paid As Decimal)
        Dim rec = Scalar("SELECT SUM(Amount) FROM dbo.Receipts WHERE Mode <> 'CASH' AND ReceiptDate BETWEEN @from AND @to",
                         P("@from", fromDate.Date), P("@to", toDate.Date))
        Dim paid = Scalar("SELECT SUM(Amount) FROM dbo.SupplierPayments WHERE Mode <> 'CASH' AND PaymentDate BETWEEN @from AND @to",
                          P("@from", fromDate.Date), P("@to", toDate.Date))
        Return (If(rec Is Nothing, 0D, CDec(rec)), If(paid Is Nothing, 0D, CDec(paid)))
    End Function

#End Region

#Region "Admin dashboard"

    ''' <summary>Where cash taken out of the drawer can go (Cash Transfer); saved as cash-book head "Transfer to …".</summary>
    Public ReadOnly TransferPlaces As String() = {"Bank", "Home (Ghar)", "Owner", "Other"}

    ''' <summary>Cash taken out of the drawer at closing (to the bank, home …). What is left stays in the drawer for tomorrow.</summary>
    Public Function SaveCashTransfer(entryDate As Date, amount As Decimal, place As String, remarks As String) As Integer
        Return SaveCashEntry(entryDate, False, "Transfer to " & place.Trim(), amount, remarks)
    End Function

    ''' <summary>Cash in the drawer at the end of a day (everything that went in and out up to and including that day).</summary>
    Public Function CashInDrawer(asOf As Date) As Decimal
        Return CDec(If(Scalar("SELECT SUM(CashIn - CashOut) FROM dbo.vCashMovements WHERE TxnDate <= @d", P("@d", asOf.Date)), 0D))
    End Function

    ''' <summary>Heads of cash going out that are not shop expenses (money moved, not spent): left out of net profit.</summary>
    Private Const NotExpenseSql As String = "(Head LIKE 'Transfer%' OR Head IN ('Owner Withdrawal', 'Bank Deposit'))"

    ''' <summary>Everything the four dashboard cards show for a period.</summary>
    Public Function Dashboard(fromDate As Date, toDate As Date) As DashboardSummary
        Dim ps = Function() New SqlParameter() {P("@from", fromDate.Date), P("@to", toDate.Date)}
        Dim r = Table($"
            SELECT
              (SELECT ISNULL(SUM(Payable), 0) FROM dbo.SalesInvoices WHERE SaleType = 'CASH'   AND InvoiceDate BETWEEN @from AND @to) AS CashSales,
              (SELECT COUNT(*)               FROM dbo.SalesInvoices WHERE SaleType = 'CASH'   AND InvoiceDate BETWEEN @from AND @to) AS CashBills,
              (SELECT ISNULL(SUM(Payable), 0) FROM dbo.SalesInvoices WHERE SaleType = 'CREDIT' AND InvoiceDate BETWEEN @from AND @to) AS CreditSales,
              (SELECT COUNT(*)               FROM dbo.SalesInvoices WHERE SaleType = 'CREDIT' AND InvoiceDate BETWEEN @from AND @to) AS CreditBills,
              (SELECT ISNULL(SUM(Payable), 0) FROM dbo.SalesReturns  WHERE SaleType = 'CASH'   AND ReturnDate BETWEEN @from AND @to) AS CashReturns,
              (SELECT ISNULL(SUM(Payable), 0) FROM dbo.SalesReturns  WHERE SaleType = 'CREDIT' AND ReturnDate BETWEEN @from AND @to) AS CreditReturns,
              (SELECT ISNULL(SUM(CashIn - CashOut), 0) FROM dbo.vCashMovements WHERE TxnDate < @from) AS Opening,
              (SELECT ISNULL(SUM(CashIn - CashOut), 0) FROM dbo.vCashMovements WHERE TxnDate BETWEEN @from AND @to) AS CashMoved,
              (SELECT ISNULL(SUM(Amount), 0) FROM dbo.CashEntries WHERE Direction = 'OUT' AND Head LIKE 'Transfer%'
                                                                   AND EntryDate BETWEEN @from AND @to) AS Transferred,
              (SELECT ISNULL(SUM(Amount), 0) FROM dbo.CashEntries WHERE Direction = 'OUT' AND NOT {NotExpenseSql}
                                                                   AND EntryDate BETWEEN @from AND @to) AS Expenses,
              (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Receipts WHERE ReceiptDate BETWEEN @from AND @to) AS Received,
              (SELECT ISNULL(SUM(OpeningBalance), 0) FROM dbo.Customers)
                + (SELECT ISNULL(SUM(Payable), 0) FROM dbo.SalesInvoices WHERE SaleType = 'CREDIT' AND AccountId IS NOT NULL)
                - (SELECT ISNULL(SUM(Payable), 0) FROM dbo.SalesReturns  WHERE SaleType = 'CREDIT' AND AccountId IS NOT NULL)
                - (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Receipts) AS Outstanding", ps()).Rows(0)
        Dim s As New DashboardSummary With {
            .FromDate = fromDate.Date, .ToDate = toDate.Date,
            .CashSales = CDec(r("CashSales")), .CashBills = CInt(r("CashBills")),
            .CreditSales = CDec(r("CreditSales")), .CreditBills = CInt(r("CreditBills")),
            .CashReturns = CDec(r("CashReturns")), .CreditReturns = CDec(r("CreditReturns")),
            .OpeningCash = CDec(r("Opening")), .Transferred = CDec(r("Transferred")), .Expenses = CDec(r("Expenses")),
            .Received = CDec(r("Received")), .Outstanding = CDec(r("Outstanding"))}
        s.ClosingCash = s.OpeningCash + CDec(r("CashMoved"))
        Dim pr = Table($"SELECT ISNULL(SUM(Net), 0) AS Net, ISNULL(SUM(Cost), 0) AS Cost,
                               ISNULL(SUM(CASE WHEN NoCost = 1 AND Qty > 0 THEN 1 ELSE 0 END), 0) AS NoCost
                        FROM ({ProfitLinesSql}) x", ps()).Rows(0)
        s.ProfitSales = CDec(pr("Net"))
        s.ProfitCost = CDec(pr("Cost"))
        s.ItemsWithoutCost = CInt(pr("NoCost"))
        Return s
    End Function

    ''' <summary>
    ''' Every item sold (+) and returned (−) in the period with what it brought in after the bill discount (Net) and what it
    ''' cost (Qty × cost price at the time of sale). Profit = Net − Cost. Charges added to a bill (Expenses) are not profit.
    ''' </summary>
    Private Const ProfitLinesSql As String = "
        SELECT 'SALE' AS Kind, h.InvoiceNo AS DocNo, h.InvoiceDate AS DocDate, h.SaleType, ISNULL(h.AccountTitle, '') AS Customer,
               l.ProductId, ISNULL(l.Code, '') AS Code, l.Description, l.Unit, l.Qty,
               CAST(l.Value * CASE WHEN h.GrossTotal > 0 THEN (h.GrossTotal - h.Discount) / h.GrossTotal ELSE 1 END AS DECIMAL(18,2)) AS Net,
               CAST(l.Qty * ISNULL(l.UnitCost, 0) AS DECIMAL(18,2)) AS Cost,
               CASE WHEN ISNULL(l.UnitCost, 0) = 0 THEN 1 ELSE 0 END AS NoCost
        FROM dbo.SalesInvoiceLines l JOIN dbo.SalesInvoices h ON h.InvoiceNo = l.InvoiceNo
        WHERE h.InvoiceDate BETWEEN @from AND @to
        UNION ALL
        SELECT 'RETURN', h.ReturnNo, h.ReturnDate, h.SaleType, ISNULL(h.AccountTitle, ''),
               l.ProductId, ISNULL(l.Code, ''), l.Description, l.Unit, -l.Qty,
               -CAST(l.Value * CASE WHEN h.GrossTotal > 0 THEN (h.GrossTotal - h.Discount) / h.GrossTotal ELSE 1 END AS DECIMAL(18,2)),
               -CAST(l.Qty * ISNULL(l.UnitCost, 0) AS DECIMAL(18,2)),
               CASE WHEN ISNULL(l.UnitCost, 0) = 0 THEN 1 ELSE 0 END
        FROM dbo.SalesReturnLines l JOIN dbo.SalesReturns h ON h.ReturnNo = l.ReturnNo
        WHERE h.ReturnDate BETWEEN @from AND @to"

    ''' <summary>Profit of each bill (and each return, as a minus) in the period, newest first.</summary>
    Public Function ProfitByInvoice(fromDate As Date, toDate As Date) As DataTable
        Return Table($"
            SELECT DocNo AS [No], Kind AS [Kind], MIN(DocDate) AS [Date], MIN(SaleType) AS [Type], MIN(Customer) AS [Customer],
                   COUNT(*) AS [Items], SUM(Net) AS [Sale], SUM(Cost) AS [Cost], SUM(Net) - SUM(Cost) AS [Profit],
                   CAST(CASE WHEN SUM(Net) <> 0 THEN (SUM(Net) - SUM(Cost)) * 100 / SUM(Net) END AS DECIMAL(9,1)) AS [Margin %],
                   SUM(NoCost) AS [No Cost]
            FROM ({ProfitLinesSql}) x
            GROUP BY Kind, DocNo
            ORDER BY MIN(DocDate) DESC, Kind DESC, DocNo DESC",
            P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Profit of each product in the period (sold − returned), most profit first.</summary>
    Public Function ProfitByProduct(fromDate As Date, toDate As Date) As DataTable
        Return Table($"
            SELECT MIN(Code) AS [Code], MIN(Description) AS [Product], MIN(Unit) AS [Unit],
                   SUM(Qty) AS [Qty Sold], SUM(Net) AS [Sale], SUM(Cost) AS [Cost], SUM(Net) - SUM(Cost) AS [Profit],
                   CAST(CASE WHEN SUM(Net) <> 0 THEN (SUM(Net) - SUM(Cost)) * 100 / SUM(Net) END AS DECIMAL(9,1)) AS [Margin %],
                   SUM(NoCost) AS [No Cost]
            FROM ({ProfitLinesSql}) x
            GROUP BY ISNULL(CAST(ProductId AS NVARCHAR(20)), 'D:' + Description + '|' + Unit)
            ORDER BY SUM(Net) - SUM(Cost) DESC",
            P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Sales Report: one row per day — cash sale, credit sale, returns and net.</summary>
    Public Function DailySales(fromDate As Date, toDate As Date) As DataTable
        Return Table("
            SELECT D AS [Date], SUM(CashS) AS [Cash Sale], SUM(CashB) AS [Cash Bills], SUM(CreditS) AS [Credit Sale], SUM(CreditB) AS [Credit Bills],
                   SUM(CashS + CreditS) AS [Total Sale], SUM(Ret) AS [Returns], SUM(CashS + CreditS - Ret) AS [Net Sale]
            FROM (SELECT InvoiceDate AS D,
                         CASE WHEN SaleType = 'CASH' THEN Payable ELSE 0 END AS CashS, CASE WHEN SaleType = 'CASH' THEN 1 ELSE 0 END AS CashB,
                         CASE WHEN SaleType = 'CREDIT' THEN Payable ELSE 0 END AS CreditS, CASE WHEN SaleType = 'CREDIT' THEN 1 ELSE 0 END AS CreditB,
                         CAST(0 AS DECIMAL(18,2)) AS Ret
                  FROM dbo.SalesInvoices WHERE InvoiceDate BETWEEN @from AND @to
                  UNION ALL
                  SELECT ReturnDate, 0, 0, 0, 0, Payable FROM dbo.SalesReturns WHERE ReturnDate BETWEEN @from AND @to) x
            GROUP BY D ORDER BY D DESC",
            P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Sales Report: the bills of a type (CASH / CREDIT) in the period with their profit, newest first.</summary>
    Public Function SalesBills(fromDate As Date, toDate As Date, saleType As String) As DataTable
        Return Table("
            SELECT h.InvoiceNo AS [Bill No], h.InvoiceDate AS [Date], FORMAT(h.CreatedAt, 'hh:mm tt') AS [Time],
                   ISNULL(h.AccountTitle, '') AS [Customer], ISNULL(c.Phone, '') AS [Mobile],
                   (SELECT COUNT(*) FROM dbo.SalesInvoiceLines l WHERE l.InvoiceNo = h.InvoiceNo) AS [Items],
                   h.Payable AS [Bill Amount], ISNULL(r.Returned, 0) AS [Returned],
                   CAST(ISNULL(pl.V, 0) * CASE WHEN h.GrossTotal > 0 THEN (h.GrossTotal - h.Discount) / h.GrossTotal ELSE 1 END
                        - ISNULL(pl.C, 0) AS DECIMAL(18,2)) AS [Profit],
                   ISNULL(s.Name, '') AS [Salesman], h.CreatedBy AS [User]
            FROM dbo.SalesInvoices h
            LEFT JOIN dbo.Customers c ON c.AccountId = h.AccountId
            LEFT JOIN dbo.Salesmen s ON s.SmCode = h.SmCode
            OUTER APPLY (SELECT SUM(x.Payable) AS Returned FROM dbo.SalesReturns x WHERE x.OrigInvoiceNo = h.InvoiceNo) r
            OUTER APPLY (SELECT SUM(l.Value) AS V, SUM(l.Qty * ISNULL(l.UnitCost, 0)) AS C
                         FROM dbo.SalesInvoiceLines l WHERE l.InvoiceNo = h.InvoiceNo) pl
            WHERE h.SaleType = @type AND h.InvoiceDate BETWEEN @from AND @to
            ORDER BY h.InvoiceNo DESC",
            P("@type", saleType), P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

    ''' <summary>Sales Report: returns in the period, newest first.</summary>
    Public Function SalesReturnList(fromDate As Date, toDate As Date) As DataTable
        Return Table("
            SELECT h.ReturnNo AS [Return No], h.ReturnDate AS [Date], h.SaleType AS [Type], ISNULL(h.AccountTitle, '') AS [Customer],
                   ISNULL(CAST(h.OrigInvoiceNo AS NVARCHAR(20)), '') AS [Against Bill],
                   (SELECT COUNT(*) FROM dbo.SalesReturnLines l WHERE l.ReturnNo = h.ReturnNo) AS [Items],
                   h.Payable AS [Amount], h.CreatedBy AS [User]
            FROM dbo.SalesReturns h
            WHERE h.ReturnDate BETWEEN @from AND @to
            ORDER BY h.ReturnNo DESC",
            P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

#End Region

#Region "Purchase returns"

    Public Function NextPurchaseReturnNo() As Integer
        Return CInt(Scalar("SELECT ISNULL(MAX(PReturnNo), 0) + 1 FROM dbo.PurchaseReturns"))
    End Function

    Private Function ReadPurchaseLines(cn As SqlConnection, tx As SqlTransaction, purchaseNo As Integer) As List(Of SalesInvoiceLine)
        Using cmd = MakeCmd(cn, tx, $"SELECT {LineCols} FROM dbo.PurchaseLines WHERE PurchaseNo = @no ORDER BY LineNum", {P("@no", purchaseNo)})
            Return ReadLines(cmd)
        End Using
    End Function

    Private Function ReadPurchaseReturnedLines(cn As SqlConnection, tx As SqlTransaction, purchaseNo As Integer) As List(Of SalesInvoiceLine)
        Const sql = "SELECT l.ProductId, l.Code, l.Description, l.Unit, l.Pks, l.QtyPerPack, l.Qty, l.Rate, l.DiscPct, l.Value, l.Lengths
                     FROM dbo.PurchaseReturnLines l JOIN dbo.PurchaseReturns r ON r.PReturnNo = l.PReturnNo
                     WHERE r.OrigPurchaseNo = @no"
        Using cmd = MakeCmd(cn, tx, sql, {P("@no", purchaseNo)})
            Return ReadLines(cmd)
        End Using
    End Function

    ''' <summary>Lines of a purchase that can still be returned to the supplier (bought − already returned).</summary>
    Public Function ReturnablePurchaseLines(purchaseNo As Integer) As List(Of SalesInvoiceLine)
        Using cn = Open()
            Return ComputeReturnable(ReadPurchaseLines(cn, Nothing, purchaseNo), ReadPurchaseReturnedLines(cn, Nothing, purchaseNo))
        End Using
    End Function

    ''' <summary>
    ''' Saves goods sent back to a supplier and takes them out of stock (cost price is not changed).
    ''' A credit return reduces what we owe the supplier; a cash return is cash in. Against a purchase,
    ''' items must be on it and not returned twice. Returns the purchase return number.
    ''' </summary>
    Public Function SavePurchaseReturn(doc As SalesInvoiceData) As Integer
        If doc.Lines.Any(Function(l) Not l.ProductId.HasValue) Then
            Throw New InvalidOperationException("Every purchase return line must be a product from the product list.")
        End If
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    If doc.OrigInvoiceNo.HasValue Then
                        Dim orig = doc.OrigInvoiceNo.Value
                        Using cmd = MakeCmd(cn, tx, "SELECT COUNT(*) FROM dbo.Purchases WHERE PurchaseNo = @no", {P("@no", orig)})
                            If CInt(cmd.ExecuteScalar()) = 0 Then Throw New InvalidOperationException($"Purchase {orig} does not exist.")
                        End Using
                        CheckReturnQuantities(ReadPurchaseLines(cn, tx, orig), ReadPurchaseReturnedLines(cn, tx, orig),
                                              doc.Lines, $"purchase {orig}", "bought")
                    End If

                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, "SELECT ISNULL(MAX(PReturnNo), 0) + 1 FROM dbo.PurchaseReturns WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using

                    Using cmd = MakeCmd(cn, tx,
                        "INSERT INTO dbo.PurchaseReturns (PReturnNo, ReturnDate, ReturnType, SupplierId, SupplierTitle, OrigPurchaseNo, Remarks,
                                                          TotalPks, TotalQty, GrossTotal, Discount, Expenses, Payable, CreatedBy)
                         VALUES (@no, @date, @type, @sup, @title, @orig, @remarks, @pks, @qty, @gross, @disc, @exp, @pay, @user)", {
                        P("@no", no), P("@date", doc.InvoiceDate.Date), P("@type", doc.SaleType), P("@sup", doc.AccountId),
                        P("@title", NullIfEmpty(doc.AccountTitle)), P("@orig", doc.OrigInvoiceNo), P("@remarks", NullIfEmpty(doc.Remarks)),
                        P("@pks", doc.TotalPks), P("@qty", doc.TotalQty), P("@gross", doc.GrossTotal), P("@disc", doc.Discount),
                        P("@exp", doc.Expenses), P("@pay", doc.Payable), P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using

                    Dim affectsStock = True
                    If doc.OrigInvoiceNo.HasValue Then
                        Using cmd = MakeCmd(cn, tx, "SELECT AddsStock FROM dbo.Purchases WHERE PurchaseNo = @n", {P("@n", doc.OrigInvoiceNo.Value)})
                            affectsStock = CBool(cmd.ExecuteScalar())
                        End Using
                    End If
                    Dim lineSql = $"INSERT INTO dbo.PurchaseReturnLines (PReturnNo, LineNum, {LineCols})
                        VALUES (@no, @line, @pid, @code, @desc, @unit, @pks, @qp, @qty, @rate, @disc, @value, @lengths)"
                    Dim lineNum = 0
                    For Each ln In doc.Lines
                        lineNum += 1
                        Using cmd = MakeCmd(cn, tx, lineSql, {
                            P("@no", no), P("@line", lineNum), P("@pid", ln.ProductId), P("@code", NullIfEmpty(ln.Code)),
                            P("@desc", ln.Description), P("@unit", ln.Unit), P("@pks", ln.Pks), P("@qp", ln.QtyPerPack),
                            P("@qty", ln.Qty), P("@rate", ln.Rate), P("@disc", ln.DiscPct), P("@value", ln.Value),
                            P("@lengths", NullIfEmpty(ln.Lengths))})
                            cmd.ExecuteNonQuery()
                        End Using
                        ' Goods of a "record only" purchase never entered the stock, so returning them does not take stock out.
                        If affectsStock Then
                            Using cmd = MakeCmd(cn, tx, "UPDATE dbo.Products SET StockQty = StockQty - @qty WHERE ProductId = @pid",
                                                {P("@qty", ln.Qty), P("@pid", ln.ProductId.Value)})
                                cmd.ExecuteNonQuery()
                            End Using
                            ' Fabric: thans sent back leave the shop
                            ApplyRolls(cn, tx, ln.ProductId.Value, ln.Pks, ln.QtyPerPack, ln.Qty, ln.Lengths,
                                       isIn:=False, source:="PURCHASE RETURN", sourceNo:=no)
                        End If
                    Next

                    tx.Commit()
                    doc.DocNo = no
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    Public Function LoadPurchaseReturn(no As Integer) As SalesInvoiceData
        Dim dt = Table("SELECT ReturnDate, ReturnType, SupplierId, SupplierTitle, OrigPurchaseNo, Remarks, TotalPks, TotalQty,
                               GrossTotal, Discount, Expenses, Payable, CreatedBy
                        FROM dbo.PurchaseReturns WHERE PReturnNo = @no", P("@no", no))
        If dt.Rows.Count = 0 Then Return Nothing
        Dim r = dt.Rows(0)
        Dim doc As New SalesInvoiceData With {
            .DocNo = no, .InvoiceDate = CDate(r("ReturnDate")), .SaleType = CStr(r("ReturnType")),
            .AccountId = If(r.IsNull("SupplierId"), New Integer?(), CInt(r("SupplierId"))),
            .AccountTitle = Str(r, "SupplierTitle"),
            .OrigInvoiceNo = If(r.IsNull("OrigPurchaseNo"), New Integer?(), CInt(r("OrigPurchaseNo"))),
            .Remarks = Str(r, "Remarks"),
            .TotalPks = CDec(r("TotalPks")), .TotalQty = CDec(r("TotalQty")), .GrossTotal = CDec(r("GrossTotal")),
            .Discount = CDec(r("Discount")), .Expenses = CDec(r("Expenses")), .Payable = CDec(r("Payable")),
            .CreatedBy = Str(r, "CreatedBy")}
        Using cn = Open()
            Using cmd = MakeCmd(cn, Nothing, $"SELECT {LineCols} FROM dbo.PurchaseReturnLines WHERE PReturnNo = @no ORDER BY LineNum", {P("@no", no)})
                doc.Lines = ReadLines(cmd)
            End Using
        End Using
        Return doc
    End Function

#End Region

#Region "Receipts / payments (vouchers) and statements"

    Private Function VoucherTable(forSupplier As Boolean) As (Table As String, NoCol As String, DateCol As String, PartyCol As String)
        If forSupplier Then Return ("dbo.SupplierPayments", "PaymentNo", "PaymentDate", "SupplierId")
        Return ("dbo.Receipts", "ReceiptNo", "ReceiptDate", "AccountId")
    End Function

    ''' <summary>Next customer receipt or supplier payment number.</summary>
    Public Function NextVoucherNo(forSupplier As Boolean) As Integer
        Dim t = VoucherTable(forSupplier)
        Return CInt(Scalar($"SELECT ISNULL(MAX({t.NoCol}), 0) + 1 FROM {t.Table}"))
    End Function

    ''' <summary>Saves a customer receipt or a supplier payment; returns its number.</summary>
    Public Function SaveVoucher(forSupplier As Boolean, voucherDate As Date, partyId As Integer, amount As Decimal,
                                mode As String, refNo As String, remarks As String) As Integer
        Dim t = VoucherTable(forSupplier)
        Using cn = Open()
            Using tx = cn.BeginTransaction(IsolationLevel.Serializable)
                Try
                    Dim no As Integer
                    Using cmd = MakeCmd(cn, tx, $"SELECT ISNULL(MAX({t.NoCol}), 0) + 1 FROM {t.Table} WITH (UPDLOCK, HOLDLOCK)", Nothing)
                        no = CInt(cmd.ExecuteScalar())
                    End Using
                    Using cmd = MakeCmd(cn, tx,
                        $"INSERT INTO {t.Table} ({t.NoCol}, {t.DateCol}, {t.PartyCol}, Amount, Mode, RefNo, Remarks, CreatedBy)
                          VALUES (@no, @date, @party, @amt, @mode, @ref, @remarks, @user)", {
                        P("@no", no), P("@date", voucherDate.Date), P("@party", partyId), P("@amt", amount),
                        P("@mode", mode), P("@ref", NullIfEmpty(refNo)), P("@remarks", NullIfEmpty(remarks)),
                        P("@user", AppConfig.CurrentUser)})
                        cmd.ExecuteNonQuery()
                    End Using
                    tx.Commit()
                    Return no
                Catch
                    tx.Rollback()
                    Throw
                End Try
            End Using
        End Using
    End Function

    ''' <summary>Receipts (customers) or payments (suppliers), newest first; partyId 0 = all.</summary>
    Public Function VoucherList(forSupplier As Boolean, partyId As Integer) As DataTable
        Dim t = VoucherTable(forSupplier)
        Dim partyTable = If(forSupplier, "dbo.Suppliers", "dbo.Customers")
        Dim label = If(forSupplier, "Payment No", "Receipt No")
        Return Table(
            $"SELECT TOP 300 v.{t.NoCol} AS [{label}], v.{t.DateCol} AS [Date], c.Title AS [Account], v.Mode AS [Mode],
                     ISNULL(v.RefNo, '') AS [Ref No], v.Amount AS [Amount], ISNULL(v.Remarks, '') AS [Remarks], v.CreatedBy AS [User]
              FROM {t.Table} v JOIN {partyTable} c ON c.{t.PartyCol} = v.{t.PartyCol}
              WHERE (@p = 0 OR v.{t.PartyCol} = @p)
              ORDER BY v.{t.NoCol} DESC", P("@p", partyId))
    End Function

    ''' <summary>
    ''' Supplier ledger: purchases on credit (Credit = we owe more) and payments (Debit), plus the opening balance.
    ''' Balance = opening + Credit − Debit.
    ''' </summary>
    Public Function SupplierStatement(supplierId As Integer, fromDate As Date, toDate As Date, ByRef opening As Decimal) As DataTable
        opening = CDec(If(Scalar("SELECT s.OpeningBalance
              + ISNULL((SELECT SUM(Payable) FROM dbo.Purchases WHERE SupplierId = s.SupplierId AND PurchaseType = 'CREDIT' AND PurchaseDate < @from), 0)
              - ISNULL((SELECT SUM(Payable) FROM dbo.PurchaseReturns WHERE SupplierId = s.SupplierId AND ReturnType = 'CREDIT' AND ReturnDate < @from), 0)
              - ISNULL((SELECT SUM(Amount) FROM dbo.SupplierPayments WHERE SupplierId = s.SupplierId AND PaymentDate < @from), 0)
            FROM dbo.Suppliers s WHERE s.SupplierId = @id", P("@id", supplierId), P("@from", fromDate.Date)), 0D))

        Return Table("SELECT TxnDate, TxnType, DocNo, Details, Debit, Credit FROM (
                SELECT PurchaseDate AS TxnDate, 1 AS Ord, 'PURCHASE' AS TxnType, PurchaseNo AS DocNo,
                       ISNULL('Bill ' + BillNo, ISNULL(Remarks, '')) AS Details,
                       CAST(0 AS DECIMAL(18,2)) AS Debit, Payable AS Credit
                  FROM dbo.Purchases WHERE SupplierId = @id AND PurchaseType = 'CREDIT' AND PurchaseDate BETWEEN @from AND @to
                UNION ALL
                SELECT ReturnDate, 2, 'PUR. RETURN', PReturnNo,
                       CASE WHEN OrigPurchaseNo IS NULL THEN ISNULL(Remarks, '') ELSE 'Against Pur. ' + CAST(OrigPurchaseNo AS NVARCHAR(20)) END,
                       Payable, 0
                  FROM dbo.PurchaseReturns WHERE SupplierId = @id AND ReturnType = 'CREDIT' AND ReturnDate BETWEEN @from AND @to
                UNION ALL
                SELECT PaymentDate, 3, 'PAYMENT', PaymentNo, Mode + ISNULL(' ' + RefNo, ''), Amount, 0
                  FROM dbo.SupplierPayments WHERE SupplierId = @id AND PaymentDate BETWEEN @from AND @to
            ) t ORDER BY TxnDate, Ord, DocNo",
            P("@id", supplierId), P("@from", fromDate.Date), P("@to", toDate.Date))
    End Function

#End Region

End Module

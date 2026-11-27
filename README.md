# New POS (VB.NET WinForms + SQL Server)

Desktop point-of-sale for a fabric / retail shop. Built with **VB.NET**, **.NET 8 Windows Forms** and **SQL Server (Express)**.

## Run

Requirements: Windows, .NET 8 SDK (or Visual Studio 2022 with the ".NET desktop development" workload), SQL Server / SQL Server Express.

```powershell
dotnet run --project src\NewPOS\NewPOS.vbproj
```

Or open `NewPOS.sln` in Visual Studio and press F5.

On first start the app creates the database (`NewPOS`), its tables, and starting data:

| What | Value |
|---|---|
| Login | `admin` / `admin123` (change it from **Change Password**) |
| Units | THAN, MTR, GAZ, PCS, BOX, SET, DOZEN, SUIT |
| Salesmen | code 1, "Counter" |

No sample products, customers or suppliers are added: a new shop starts empty. `tools\clean-database.sql` empties an
existing database (all bills, products, customers, suppliers; keeps logins and units).

The connection string, shop name and "software by" text are in `src\NewPOS\appsettings.json`
(default: `Server=.\SQLEXPRESS;Database=NewPOS;Integrated Security=True;TrustServerCertificate=True`).

## Sales Invoice: keyboard flow

| Key | Action |
|---|---|
| Scan / type barcode or code, **Enter** | Fills description, unit, THAN/MTR and rate (a partial code opens the search list) |
| Type in **Description** | Live search list: name containing all typed words (any order), or code / barcode starting with it. **↑/↓** to move, **Enter** or click to pick, **Esc** to close. **↓** on an empty box lists all products |
| **Enter** | Next field. On **Disc %** it adds the line to the grid |
| **F6** | Switch CASH / CREDIT |
| **Ctrl+S / Ctrl+N / Ctrl+W** | Save (Update when editing) / Clear / Close |
| **F1 / Ctrl+F / F5 / F10** | Jump to Barcode / Description / Title of A/C / Salesman Name |
| **Ctrl+D / Ctrl+R** | Jump to Discount / Remarks |
| **Ctrl+E** | Credit customer details (name, mobile, address, pay-by date → Promise) |
| **Ctrl+H / Ctrl+L** | Hold the bill / Held bills (resume one) — table `HeldBills`, bill kept as JSON |
| **Ctrl+I** | Invoices screen (find, previous / next, edit, return, reprint) |
| Invoice No. + **Enter** | The box shows the next number; another number opens that saved bill for editing |
| **Esc** | Clear the item entry row |
| **Delete** (in grid) | Remove line |
| Double-click line | Move it back to the entry row for editing |
| **F2 / F3 / F4** | Open Sales Invoice / Sales History / Sales Return |
| **F7 / F8 / F9 / Shift+F9** | Open Receipts / A/C Statement / Stock Analysis / Stock Adjustment |
| **F11 / Shift+F11 / F12** | Open Purchase Entry / Purchase Return / Supplier Payments |
| **Ctrl+B** | Open Cash Book |
| **Ctrl+P** (history, receipts) | Reprint the selected document |

Calculation: `QTY = THAN/MTR` (the total of the thans; a list like `8x28` gives THAN and QTY), `VALUE = QTY × RATE × (1 − DISC%)`,
`PAYABLE = TOTAL − DISCOUNT + EXPENSES`. For CREDIT sales, `Prev. Bal` is the customer's current balance (see below).
Saving writes the header and lines and reduces product stock in one transaction.

Shortcut keys on every screen come from `ScreenForm.BindButton / BindField / BindKey`, which also write the key on the
button or caption. Common: Ctrl+S save, Ctrl+N clear, Ctrl+P print, Ctrl+W close (any screen), F5 customer / Show.

**Editing a sales invoice** (`Db.UpdateSalesInvoice`): per product, stock moves by the difference; fabric thans of a changed
product go back in and come out again as the new lines say. Balance and cash book are computed from the invoice, so they
follow. A product cannot go below the quantity already returned against the bill. `SalesInvoices.EditedBy / EditedAt`.

**Returns against a bill with a bill discount**: the return screen fills DISCOUNT with the same share
(`return total × bill discount / bill total`), so a credit customer's balance goes down by exactly what was paid.

## Sales Return

Same screen as the invoice (red header). Type the original number in **Against Inv. No.** and press **Enter**: the items that can
still be returned are loaded (sold − already returned). Delete the lines not coming back, double-click a line to change its qty, **Ctrl+S**.
Saving checks again that nothing is returned twice or that is not on the invoice, then puts the stock back.
Leave **Against Inv. No.** empty for a return without an invoice (items scanned one by one).

## Receipts and A/C Statement

**Receipts** records money received from a customer account (CASH / BANK / CHEQUE / ONLINE). **A/C Statement** lists the account's
opening balance, credit sales (debit), credit returns and receipts (credit) with a running balance, and prints on A4.

Customer balance = opening balance + credit invoices − credit returns − receipts.

## Purchases and suppliers

**Purchase Entry** is the invoice screen in purchase mode (brown header). Picking an item shows its average cost now, last purchase price, the new average cost after this purchase (live) and a Sale Rate box that updates the product's sale price on save. Choose the supplier, type the supplier's bill number,
scan items (the rate starts at the item's current cost), add bill discount / freight in DISCOUNT / EXPENSES, **Ctrl+S**.
Saving adds the stock and updates each item's **cost price** as a weighted average:

new cost = (old stock × old cost + qty × landed cost) ÷ (old stock + qty), where landed cost spreads the bill discount and
expenses over the lines. Every purchase line must be a product from the list. A CREDIT purchase adds to what you owe the supplier.

- **Add items to stock** (purchase header, default on, `Purchases.AddsStock`): off = record-only bill; supplier balance and
  cash book count it, stock / cost / thans do not. Purchase returns against it do not touch stock either.
- **Purchase first:** an unknown name on a purchase line lists similar products (`ProductSearch.Similar`) to avoid duplicates;
  **F2** (or confirming) opens `ProductEditDialog` pre-filled from the line, with no opening stock.
- **Edit:** Purchase History → Edit loads the bill (`SalesInvoiceForm.LoadPurchaseForEdit`); Update calls `Db.UpdatePurchase`,
  which applies only the difference to stock, cost and thans, stamps `EditedBy` / `EditedAt`, and refuses going below quantities
  already returned or changing fabric thans that were already sold / cut.

**Suppliers** holds the supplier list and opening balances. **Supplier Payments** records money paid (CASH / BANK / CHEQUE / ONLINE)
and prints a payment voucher. **Supplier Statement** shows credit purchases (credit), payments (debit) and the running balance payable.
**Purchase History** lists purchases with their items and reprints them.

**Purchase Return** (red header) sends goods back to a supplier. Type the purchase number in **Against Pur. No.** and press
**Enter** to load what can still be returned (bought − already returned), or leave it empty and scan items. Saving checks the
quantities against the purchase, warns if more than the stock in hand is returned, and takes the stock out (cost price unchanged).
A CREDIT return reduces what you owe the supplier; a CASH return (supplier pays you back) is cash in in the Cash Book.
**Pur. Return History** (Favorites) lists and reprints them.

Supplier balance = opening balance + credit purchases − credit purchase returns − payments.

## Products

**Products** (Favorites; **Barcodes** opens the same screen) lists products with live search by code, barcode or name, a unit
filter and **Show inactive**. **+ Add New** (Insert) and **Edit** (Enter / double-click) open the product form:
Code (next free code suggested), Barcode, Description, Unit, THAN/MTR (only for THAN), Cost Price, Sale Rate (margin shown),
Opening Stock (new products only — afterwards stock changes only through purchases, sales, returns and Stock Adjustment) and Active.

Checked before saving — **must be fixed:** code and description required, no spaces in code/barcode, numbers valid and not
negative, THAN/MTR > 0, code not already used, barcode not already used, and no code equal to another product's barcode
(or the reverse), which would make scanning ambiguous. **Confirmed once:** same name as another product, sale rate below
cost, sale rate 0, deactivating a product that still has stock. **Save & New** keeps the form open for the next product.
Products used on invoices cannot be deleted; **Deactivate** hides them from sales and purchases. The database also
refuses duplicate barcodes.

## Stock Adjustment

For stock changes that are not a sale, purchase or return: damaged, lost / theft, found, samples, own use, or a physical
stock count. Find the product (code, barcode or name — same search as the invoice), choose **Add (+)**, **Remove (−)** or
**Set to counted qty**, type the quantity (the new stock is shown), pick or type a reason, **Enter** to add the line.
One line per product; Delete removes a line; a negative result asks for confirmation. **Save** (Ctrl+S) changes the stock in
one transaction and records stock before / after (read at save time), the reason, cost value, user and time.
**History** lists adjustments with their lines and prints them on A4. Adjustments also appear in each item's movements in
Stock Analysis. Ribbon **Stock Adjust**, Favorites **Stock Adjustment**, or **Shift+F9**.

## Salesman Report

Per salesman for a period: invoices, sales, returns, **net sales**, net quantity, average invoice and **commission**
(net sales × the salesman's **Commission %**, set in Define Salesman). Sales are after the bill discount and without expenses;
returns are charged to the salesman of the sale (the return copies the SM code when loaded against an invoice).
Active salesmen without sales are listed with zeros; invoices without an SM code appear as "(No salesman)".
The lower grid lists the selected salesman's invoices and returns. **Print** (A4) and **Export CSV**.

## Token Print, Promises, Theme Setup

**Token Print** issues numbered tokens (numbering restarts every day) for customers who collect goods later: customer, phone,
invoice no., ready-by date and notes. The slip prints the token number in large type. The list shows the day's tokens;
**Mark Delivered** (or double-click) when the goods are collected; **Reprint** for a lost slip.

**Promise Entry** records a customer's promise to pay (amount and "will pay by" date) — the amount starts at the balance due.
**Promise History** lists promises (Open / Due today / Overdue / Kept / Broken / Cancelled / All) with days late and the amount
received from the customer since the promise; overdue rows are red, due today orange, and fully-paid open promises green
(ready to **Mark Kept**). The status bar shows how many open promises are due today / overdue — click it to open the history.

**Theme Setup** picks a colour scheme (Classic Green, Ocean Blue, Maroon, Slate Grey) with a live preview. The choice is saved for
that computer only (%LocalAppData%\NewPOS\ui.json) and applied after the app restarts.

## Cash Book

Shows the cash in the drawer for a day or a period: **cash sales**, **cash receipts**, **cash refunds** (cash sales returns),
**cash purchases**, **cash supplier payments**, **cash purchase returns**, and manual entries: **EXPENSE (OUT)** (rent, salary, electricity…) and
**CASH IN** (opening cash, owner investment…). Credit sales/purchases and bank / cheque / online receipts and payments are not
cash; their totals are shown under the book. Rows run in the order they happened with a running balance; the right grid totals
each type. Type the **cash counted** in the drawer to see if it is short or in excess. **Print** gives the full book on A4
or a day-close slip on a thermal printer. Manual entries can be deleted; everything else is changed from its own screen.

Start by entering the cash in the drawer once as **CASH IN → Opening Cash**.

## Stock Analysis

Lists active products with cost, stock in hand, stock value at cost and at sale rate, and purchased / sold / returned / net quantity and sales value for a period.
Filter by code, barcode or description, unit, and **All / Low / Out of stock / Negative** (low = at or below the "Low at" level).
Out-of-stock rows are red, low-stock rows orange. The lower grid shows every purchase, sale and return of the selected item.
**Print** gives an A4 stock report; **Export CSV** opens in Excel.

## Backup Data

**Backup Now** writes a verified full backup (`NewPOS_yyyyMMdd_HHmmss.bak`) to the backup folder (default `POS-Backups` on the drive the
app runs from, e.g. `D:\POS-Backups`; set `BackupFolder` in `appsettings.json`). The app gives the SQL Server service account write access
to that folder. **Copy Selected To...** copies a backup to a USB drive. **Restore** asks you to type `RESTORE`, takes a safety backup of the
current data first, replaces the database (backups from another PC work too) and restarts the app.
When closing the app it offers a backup if none was taken today (`BackupReminderOnExit`).

The SQL Server service reads and writes the backup files, so with a SQL Server on another computer the folder is on that computer.

## Printing

Invoices, returns and receipts print as an **80 mm thermal slip** or an **A4** page; statements always print on A4. Settings in `appsettings.json`:

| Setting | Values |
|---|---|
| `PrintFormat` | `Thermal80` or `A4` |
| `PrinterName` | empty = Windows default printer |
| `PrintPreview` | `true` = show preview first, `false` = print straight away |
| `PrintOnSave` | `Ask`, `Always` or `Never` |
| `ShopAddress`, `ShopPhone`, `InvoiceFooter` | printed on the slip |

## Project layout

```
src/NewPOS/
  Program.vb            start-up: settings → database → login → main window
  AppConfig.vb          appsettings.json + current user
  Db.vb                 schema creation, seed data, all SQL
  Models.vb             ProductInfo, CustomerInfo, SalesInvoiceData, SalesInvoiceLine
  PasswordHasher.vb     PBKDF2 password hashes
  Theme.vb / Ui.vb      colours, generated icons, control helpers, DPI scaling
  MainForm.vb           ribbon, Favorites sidebar, clock/calendar, status bar, screen host
  SalesInvoiceForm.vb   invoice screen; also Sales Return (isReturn), Purchase Entry (isPurchase), Purchase Return (both)
  SalesHistoryForm.vb   invoices, sales returns, purchases or purchase returns by date + their items, reprint
  ReceiptForm.vb        customer receipts; supplier payments (forSupplier:=True)
  AccountStatementForm.vb  customer or supplier ledger with running balance
  Printing.vb           PrintDoc model, builders, thermal/A4 renderer
  StockAnalysisForm.vb  stock report, item movements, print, CSV
  BackupForm.vb, DbBackup.vb  backup, copy, restore
  CashBookForm.vb       cash book, manual cash entries, cash count (view dbo.vCashMovements)
  SalesmanReportForm.vb sales, returns and commission per salesman
  TokenForm.vb          daily numbered tokens, delivered / reprint
  PromiseForm.vb        promise entry; promise history (historyMode:=True)
  ThemeSetupForm.vb     colour schemes with preview (Theme.Presets, saved per computer)
  ProductListForm.vb    product list; ProductEditDialog.vb add / edit with validation
  StockAdjustmentForm.vb  stock adjustment + AdjustmentHistoryForm
  ProductPicker.vb      shared product search (ProductSearch.Find) and search box with match list
  MasterEditorForm.vb   grid editor for Salesmen, Customers, Suppliers
  LoginForm.vb, ChangePasswordForm.vb, PlaceholderForm.vb
```

Forms are built in code (no `.Designer.vb` files). Layout is in 96-DPI pixels and scaled to the screen by `Ui.ScaleForDpi`.

## Status

Working: login, main shell, Sales Invoice, Sales Return, Sales / Return History with reprint, invoice/return/receipt printing,
Receipts, A/C Statement, Purchases, Purchase Return, Suppliers, Supplier Payments / Statement, Cash Book, Salesman Report, Token Print, Promise Entry / History, Theme Setup, Stock Analysis, Backup / Restore, Define Salesman, Products, Barcodes, Customers, Change Password, Windows Calculator.

All ribbon and Favorites screens are built. Next: delivery preparation (fresh-database setup, user management, installer).

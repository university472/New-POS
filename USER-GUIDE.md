# New POS — User Guide

How to use every screen, in the order you will need them.

---

## 1. Opening the program

Run it (see README for `dotnet run`, or double-click `NewPOS.exe`) and log in:

- **User name:** `admin`  **Password:** `admin123` → change it on day one (ribbon **Change Password**).

### The main window

| Area | What it is |
|---|---|
| **Title bar** (top) | Shop name · today's date · database name · when this version was built ("Updated") · SQL version |
| **Ribbon** (big icons) | All screens, in groups: Sales · Returns · Purchases · Tools · Promises |
| **Favorites** (left, pink header) | Short-cuts to the screens used most. Below it: clock and calendar |
| **Work area** (middle) | The screen you opened. Opening another screen keeps the first one as it was — come back to it any time |
| **Status bar** (bottom) | Promises due (click it), and the user logged in |

### Keys that work everywhere

| Key | Opens | | Key | Opens |
|---|---|---|---|---|
| **F2** | Sales Invoice | | **F9** | Stock Analysis |
| **F3** | Sales History | | **Shift+F9** | Stock Adjustment |
| **F4** | Sales Return | | **F11** | Purchase Entry |
| **F7** | Receipts | | **Shift+F11** | Purchase Return |
| **F8** | A/C Statement | | **F12** | Supplier Payment |
| **Ctrl+B** | Cash Book | | | |

### Keys inside the screens

The key is always written on the button or above the box it belongs to — e.g. **Save (Ctrl+S)**, **Title of A/C (F5)**.
The same key does the same thing on every screen:

| Key | Does | | Key | Does |
|---|---|---|---|---|
| **Enter** | next box | | **Ctrl+S** | Save |
| **Ctrl+N** | Clear / new | | **Ctrl+W** | Close the screen |
| **Ctrl+P** | Print | | **Esc** | clear the line you are typing |
| **F5** | customer box (entry screens) / Show (report screens) | | **Ctrl+F** | search box |

**Sales Invoice** (and Sales Return / Purchase): **F1** Barcode · **Ctrl+F** Description · **F5** Title of A/C · **F6** CASH/CREDIT ·
**F10** Salesman Name · **Ctrl+D** Discount · **Ctrl+R** Remarks · **Ctrl+E** credit customer details · **Ctrl+H** Hold ·
**Ctrl+L** Held bills · **Ctrl+I** Invoices.
**Invoices:** **F5** Bill No. · **Ctrl+F** customer / mobile · **PgUp / PgDn** previous / next bill · **Ctrl+E** Edit · **Ctrl+R** Return.
**Receipts / Supplier Payment:** **F5** customer · **F6** Amount. **Promise Entry / History:** **F5** customer · **F6** Bill No.
**Cash Book:** **F5** Show · **Ctrl+T** Today · **F6** Head · **Alt+A** Amount. **Reports:** **F5** Show · **Ctrl+T** Today.

---

## 2. First-time setup (do once, in this order)

1. **Shop details & printer** — open `appsettings.json` (next to `NewPOS.exe`) in Notepad: shop name, address, phone, slip footer, `PrintFormat` (`Thermal80` or `A4`), `PrinterName` (empty = Windows default). Restart the POS.
2. **Change Password** (ribbon) — type current password, new password twice.
3. **Define Salesman** (ribbon) — one row per salesman: SM Code (a number), Name, Phone, Commission %, Active.
4. **Customers** (Favorites) — one row per credit customer: Title of A/C (name), Phone, Address, **Opening Balance** (what they owe you today).
5. **Suppliers** (ribbon **Define Supplier**) — one row per supplier, **Opening Balance** = what you owe them today.
6. **Products** (Favorites) — add every item with **+ Add New** (see section 6).
7. **Cash Book** (Ctrl+B) — enter the cash now in the drawer once: Type **CASH IN**, Head **Opening Cash**, the amount, **Save Entry**.

> **Grid screens** (Salesman, Customers, Suppliers): click the **empty row at the bottom**, type, use **Tab** to move between columns, then press **Save** (or Ctrl+S). **Delete Row** removes the selected row when you save; **Reload** throws away unsaved changes.

---

## 3. Selling

### Sales Invoice (F2)

**Top row**
- **Type (F6)** — CASH or CREDIT. Press **F6** to switch.
- **Title of A/C (F5)** — customer name. For CASH you may type any name or leave it empty. For CREDIT see *Credit bills* below.
- **Invoice No.** — fills in by itself with the number this bill will get (the next number after every saved bill).
  Type the number of an older bill and press **Enter** to open that bill for editing.
- **Invoice Date**, **SM Code** (salesman number) or **Salesman Name (F10)** — choose the name from the list, the code fills in.

**Adding an item** (second row)
1. Scan the **Barcode**, or type the item **code** and press Enter — description, unit and rate fill in.
   *Or* type part of the name in **Description** (e.g. `grey`, `lawn`, `cotton white`) — a list appears: **↑/↓** then **Enter** (or click).
2. **Whole thans (fabric):** type how many thans in **THAN** and the meters of **one** than in **THAN/MTR** → **Total** = THAN × THAN/MTR and **Qty** copies it
   (or type each than as on the bill, e.g. `2x25` — see *Fabric* below). **Meters cut from a than** or **other units:** type the **Qty** directly.
3. Check **Rate**, type **Disc %** if any → **Net Value** shows.
4. Press **Enter** on Disc % (or click **Add**) → the line goes into the grid.

*Example:* scan the code → THAN `2` → THAN/MTR `25` → Total and Qty become `50` → rate `380` → Enter, Enter → line value 19,000.

**Changing lines:** double-click a line to bring it back up for editing · select a line and press **Delete** to remove it · **Esc** clears the item row.

**Bottom of the screen**
- **DISCOUNT** (on the whole bill) and **EXPENSES** (e.g. delivery) → **PAYABLE**.
- For CREDIT: **Prev. Bal** (what the customer owed), **This Bill**, **Total Payable**.
- **Save** (Ctrl+S) → "Print it now?" → Yes prints the slip. **Clear** (Ctrl+N) starts again. **Close** (Ctrl+W) closes the screen.
  After saving, the screen is empty and **Invoice No.** already shows the next number.

**Credit bills (udhaar)**
- Press **F6** for CREDIT. A **Details (Ctrl+E)** button appears.
- **Quick way:** just type the customer's name in **Title of A/C** and save. A new name gets an account by itself; the bill prints.
- **With details:** press **Ctrl+E** (or Details): **Customer name** (the only box that is needed), **Mobile number**,
  **Address**, and **Will pay by** (tick it and pick the date the customer will pay). OK → add items → Save.
  - The mobile and address are saved with the customer (shown in Invoices, Promises, and printed on the slip).
  - A **Will pay by** date makes a **Promise** for this bill's amount. If the customer pays (Receipts) by then, it closes by itself and no alert shows. If not, a red **Payment NOT received** alert appears at the top on the due date.
- Saving a CREDIT bill with **no name at all** opens the details box: type at least the name (it is needed to collect the money later).

**Hold and Held (customer rush)**
- **Hold (Ctrl+H)** puts the bill on the screen aside — items, customer, discount and all — and gives an empty screen for the next customer.
  The bill is kept safely (even if the computer is switched off).
- **Held: 2 (Ctrl+L)** shows how many bills are waiting. Press it → choose a bill → **Resume (Enter)**. The bill comes back:
  add more items, remove items (select → Delete), change quantities (double-click), then **Save** as usual.
  If the screen already has another unsaved bill, you are asked whether to hold that one too.
- **Delete** in the Held list throws a held bill away (it was never saved, so stock and balances are not touched).

**Invoices (Ctrl+I)** opens the Invoices screen (below).

### Invoices (Ctrl+I on the Sales Invoice, ribbon or Favorites)
Every saved bill, newest first, with **Bill Amount**, **Return Amount** (what came back against it) and **Net Amount**.
- **Find a bill:** type its number in **Bill No. (F5)** + Enter · or part of the customer's name / mobile in **Ctrl+F** + Enter ·
  or choose dates (tick **All dates** for every bill).
- **< Previous (PgUp) / Next > (PgDn)** go bill by bill. The items of the bill are shown below, with what was already returned.
- **Edit Bill (Ctrl+E)** (or double-click / Enter) opens the bill in the Sales Invoice screen as **"EDIT Sales Invoice No. …"**:
  scan more items to add them, select a line + **Delete** to remove it, double-click a line to change its quantity or rate,
  change discount / customer / CASH-CREDIT → **Update (Ctrl+S)**. The bill keeps its number.
  - **Stock** changes only by the difference (5 shirts instead of 3 = 2 more out of stock; a removed item goes back into stock).
  - **Credit customer's balance** and the **Cash Book** follow the new total automatically.
  - A bill with a return against it can still be edited, but an item cannot go below what was already returned.
  - **Clear (Ctrl+N)** cancels the edit without changing anything.
- **Return (Ctrl+R)** opens Sales Return with this bill's items loaded. **Print (Ctrl+P)** reprints the bill. **New Bill (Ctrl+N)** goes to the Sales Invoice.

### Sales History (F3)
Choose **From / To** dates, **Type** (All / Cash / Credit), optionally an invoice number or customer name → **Show** (F5). Click an invoice to see its items below. **Print** (or double-click, or Ctrl+P) reprints it. **Edit** (Ctrl+E) opens the selected invoice for editing.

### Sales Return (F4)
1. Type the original invoice number in **Against Inv. No.** and press **Enter** — the items that can still be returned are loaded
   (or use **Return** in the Invoices screen).
2. Remove lines that are **not** coming back (select → Delete). Double-click a line to change its quantity.
3. **Ctrl+S** — stock goes back up; for CREDIT the customer's balance goes down; for CASH it shows as a refund in the Cash Book.

**Credit customer returns goods:** the return is CREDIT like the bill, so the customer's balance goes down by the refund.
If the bill had a **bill discount**, the refund gets the same share of it, so the customer gets back exactly what was paid for
those items. *Example:* bill 8,000 − discount 500 = 7,500; 2 shirts of 1,000 come back → refund 2,000 − 125 = **1,875**;
balance 7,500 → **5,625**. The Invoices screen shows the bill as Bill 7,500 · Returned 1,875 · Net 5,625.

No invoice? Leave **Against Inv. No.** empty and scan the items like a sale.
The program refuses to return more than was sold, or an item that was not on that invoice.

**Return History** (Favorites) — same as Sales History, for returns.

### Token Print (ribbon → More Tools)
For goods the customer collects later (stitching, cutting). Type customer, phone, invoice no., tick **Ready by** and pick the date, notes → **Issue & Print**. The slip shows a big token number (numbers start at 1 every day). When the customer collects, select the token → **Mark Delivered** (or double-click). **Reprint** for a lost slip.

---

### Fabric: Than + Meter / Gaz

Fabric products (tick **Fabric — kept in Than, sold by meter / gaz** in the product form; items with unit THAN are fabric
automatically) keep every than with its own length. Stock shows as **"9 than + 2 cut (31 m) = 297 m"** — in the
product search list, the message under the entry row, Products (**Than** / **Cut** columns), Stock Analysis (**Than**) and the product form.

**THAN = how many thans, THAN/MTR = meters / gaz of ONE than, Total = THAN × THAN/MTR (Qty copies it).** If the thans have different lengths, type them as on the bill. If only the total is known, leave THAN/MTR empty and type the total in **Qty** — it is shared evenly (9 than, Qty 172 → 8 × 19.11 + 19.12):

| Type | Means | THAN | Qty (Saafi Gazana) |
|---|---|---|---|
| THAN 8, THAN/MTR 28 | 8 thans of 28 m | 8 | 224 |
| THAN 9, Qty 172 (THAN/MTR empty) | 9 thans, 172 m together | 9 | 172 |
| 8x28 | 8 thans of 28 | 8 (filled in) | 224 (filled in) |
| +20 | 1 than of 20 | 1 | 20 |
| 42+40+38 | 3 thans of different lengths | 3 | 120 |
| THAN 0, Qty 10 | 10 m cut from a than | 0 | 10 |

- **Purchase:** THAN 8, THAN/MTR 28 (or THAN/MTR 8x28), Buy Rate 281 → Total / Qty 224, value 62,944. Each than is added to stock with its length.
- **Sale of part of a than** (THAN 0, Qty 10): cut from a than that is already open; otherwise the shortest full than that is long enough is opened. The rest stays as a cut piece.
- **Sale of a complete than** (THAN 1, THAN/MTR 28): a than of 28 leaves the stock (if no than is exactly 28, the meters are cut from the thans).
- **Return of part** (e.g. 3 m): comes back as a cut piece. **Return of a complete than**: comes back as a full than.
- **Purchase Return** and **Stock Adjustment** follow the same rules.
- **New fabric product, Opening Stock:** two boxes — **than** (how many) and total meters (or 8x28+42). Empty = no opening stock.
- **Opening stock, then the purchase bill for the same goods:** in Purchase Entry, picking the product fills THAN, THAN/MTR and Qty from the opening stock. When you add the line, the POS asks **"Is this bill for those same goods?"** — **Yes** = the purchase replaces the opening stock (not counted twice); **No** = new goods, added on top. Asked only for the first purchase of the product.
- **Product form → Set thans in stock…** (fabric products): after counting the shop, type the thans (5x28+42) and the cut pieces (13+7.5). They replace the system's list; a change in total length is saved as a Stock Adjustment "Than count".
- **New fabric product:** Opening thans 8x28+42 (or a plain length for stock that is not in thans).
- Stock that existed before thans were tracked shows as **"… m not in thans"** until you use *Set thans in stock*.
- PCS and other products work exactly as before (Qty only).

## 4. Customer money

### Receipts (F7)
Money a customer pays on their account. Choose the customer (their **current balance** shows) → **Amount** → **Mode** (CASH / BANK / CHEQUE / ONLINE) → cheque or reference no. → remarks → **Save** (Ctrl+S) → print the receipt. The list below shows that customer's receipts; **Print Selected** reprints one.

### A/C Statement (F8)
Choose the customer, **From / To** → **Show**: opening balance, every credit sale, return and receipt, and the running balance. **Print** gives an A4 statement to hand to the customer.

### Promise Entry (ribbon)
When a customer says "I'll pay by Friday": find the customer → amount → **Will pay by** date → remarks → **Save Promise** (Ctrl+S).
- **By name (F5):** type the name or **part of it** (or the mobile number) and press Enter. One match is chosen; several matches open a list.
  The amount starts at their balance due.
- **By bill number (F6):** type the bill number and press Enter: the bill's customer is chosen, the amount is the bill amount,
  and the promise is linked to that bill.
- A CREDIT bill saved with a **Will pay by** date already has its promise — no need to enter it again.

### Promise History (ribbon, or click the status bar message)
Search by **Customer / mobile (F5)** (part of the name is enough) or by **Bill No. (F6)** — both + Enter.
**Show:** Open / Due today / Overdue / Kept / Broken / Cancelled / All. Red = overdue, orange = due today, green = already paid since the promise. **Received Since** shows what they paid after promising. Select a row → **Mark Kept**, **Mark Broken** or **Cancel Promise**. **Print** for a calling list.

---

## 5. Buying

### Purchase Entry (F11)
Like a sale, for goods you receive: **Type** CASH/CREDIT (F6) → **Supplier** → **Supplier Bill No.** → items (the rate starts at your current **cost**) → bill **DISCOUNT** / **EXPENSES** (freight) → **Ctrl+S**.
When you pick an item, a third row shows **Avg cost now** (what your stock cost on average), **Last bought at** (last price and date), **New avg cost** (worked out as you type the Buy Rate and Qty) and **Sale Rate** (starts at the current sale price — change it if the new price means a new selling price) with the **margin**. **Enter** on Disc % goes to Sale Rate; **Enter** there adds the line. The grid shows **AVG COST** and **SALE RATE** for every line.
Saving: stock goes up, each item's **cost price** becomes the new average (including its share of bill discount and freight), and its **sale rate** is changed to what you entered. An item whose cost was 0 (never set) simply takes this purchase price as its cost. CREDIT adds to what you owe the supplier.
**Add items to stock** (tick box next to the date, ticked by default): untick it to save the bill **as a record only** — the supplier balance and cash book still count it, but stock and average cost do not change (use it for a bill whose goods were already counted, or goods that are not for sale). History shows such bills as **Stock: No (record)**; a Purchase Return against them does not take stock out either.

**New item on the bill (purchase first):** type its name in Description and press **Enter**.
- If similar products exist, they are listed first — if one is the same item, pick it (↑/↓ + Enter) so it is not added twice.
- Otherwise (or press **F2**) a short **Add Product** form opens, already filled from the line: name, unit, buy rate as cost, sale rate, and "Fabric" when THAN was entered. Check the name, unit and sale rate → **Save**. It has no opening stock: the stock comes from this purchase. The line stays filled — enter the qty and add it.
- Products can still be added first in **Products** — both ways give the same result.

**Repeat purchase of an item you already have:** just pick it (code, barcode or name) and enter the new qty and buy rate. Stock goes up, the average cost is recalculated, and the sale rate can be changed on the same line. Never create a second product for the same item.

### Purchase History (ribbon)
List of purchases by date, items below, reprint. Columns **Stock** (Yes / No (record)) and **Edited** (who changed the bill last, and when).

**Edit** (button): opens the selected purchase in Purchase Entry ("EDIT Purchase No. …"). Double-click a line to change it, **Delete** removes it, add missing lines, change supplier / date / discount / freight / the stock tick → **Update** (Ctrl+S). Stock and average cost change only by the difference, as if the bill had been entered correctly the first time. **Clear** cancels the edit.
The POS refuses an edit that would make a line less than what was already **returned** to the supplier against this bill, and for fabric it refuses changing the qty / thans once a than of this bill has been **sold or cut** (prices can still be corrected) — use Purchase Return or Stock Adjustment for those.

### Purchase Return (Shift+F11)
Goods sent back to the supplier: type the purchase number in **Against Pur. No.** → **Enter** loads what can still be returned → remove lines not going back → **Ctrl+S**. Stock goes down; CREDIT reduces what you owe; CASH (the supplier pays you back) shows as cash in. **Pur. Return History** in Favorites.

### Supplier Payment (F12)
Money you pay a supplier: supplier (balance payable shows) → amount → mode → cheque/reference → **Save** → prints a payment voucher.

### Supplier Statement (ribbon)
Supplier, dates → **Show**: purchases on credit, returns, payments and the balance you owe. **Print** on A4.

---

## 6. Products and stock

### Products (Favorites)
Search by code, barcode or name; filter by unit; **Show inactive** to see hidden items.

- **+ Add New** (or the **Insert** key):
  - **Code** — the next free number is filled in.
  - **Barcode** — a barcode number is made by itself (4 or 6 digits, chosen on Barcode Labels). If the item already has a maker's barcode, scan it into the box instead. **New number** makes another one.
  - **Description**, **Unit**; **THAN/MTR** (metres per roll) only for unit THAN.
  - **Cost Price**, **Sale Rate** — the margin shows as you type.
  - **Opening Stock** — goods **already in the shop** today (old stock). New goods you buy come in through **Purchase Entry**. Fabric: type how many **than**; if every than is the usual length (THAN/MTR) the meters are filled in by themselves, otherwise type the total meters or e.g. 8x20+18+22.
  - **Stock alert at** — `20` **m** and / or `1` **than** (than only for fabric): when the stock falls to that level, an alert shows at the top (blank = no alert).
  - **Save** (or **Save & New** to add the next one straight away).
  - Problems are listed in red (e.g. "Barcode already on …") and must be fixed; "sale rate below cost" or "same name" only ask you to confirm.
- **Edit** (or double-click) — change anything except stock.
- **Deactivate** — hides an item from sales and purchases (items already sold cannot be deleted). **Activate** brings it back.
- **Print Barcode** (Ctrl+P) — opens Barcode Labels with this product ticked.

### Barcode Labels (Favorites, ribbon Tools)
Print stickers for the products: shop name, product name, the barcode, its number and the price.
1. Search and tick the products in **Print**; type how many stickers in **Labels** (**Labels = Stock** gives one per piece in stock).
2. Choose the **Label size** (38 x 25, 50 x 25, 50 x 30 mm label printer, or an A4 sheet of 3 x 8) and the **Printer**.
3. **Print Labels** (Ctrl+P) — the preview opens first.

Products added before this have no barcode: press **Give Barcodes to Products Without One** once. **New barcodes** = 4 digits (the product code itself, e.g. 1003) or 6 digits (100001, 100002 …).
At the counter, scan the sticker, type the number in the **Barcode** box (F1), or type the name in **Description** — all three add the item.

### Stock Adjustment (Shift+F9)
For stock changes that are not a sale or purchase: **damaged**, **lost**, **found**, samples, or a **stock count**.
1. Find the product (code, barcode or name).
2. **Adjust:** **Add (+)**, **Remove (−)**, or **Set to counted qty** (type what you counted on the shelf).
3. **Qty** → check **New stock** → pick a **Reason** → **Enter** adds the line.
4. Add more lines, type **Remarks** (e.g. "monthly count") → **Save** (Ctrl+S).

**History** shows past adjustments and prints them.

### Alerts (yellow bar at the top)
- **Low stock / OUT OF STOCK** — a product reached its **Stock alert at** level.
- **Payment due TODAY / Payment NOT received** — a credit customer did not pay by the **Will pay by** date.
- **Open** goes to Stock Analysis or Promise History. **✕** closes the alert; it does not come back (a stock alert comes back only after the product is refilled and runs low again).

### Stock Analysis (F9)
Every product with cost, rate, **stock**, stock value at cost and at sale rate, and what was purchased / sold / returned in the chosen period.
**Show:** All / Low stock (at or below "Low at") / Out of stock / Negative. Red rows = out of stock, orange = low.
Click a product: the green box says in plain words what **came in** (old stock + purchases, thans and meters), what was **sold** (whole thans and meters cut) and what is **left now** (full thans + cut pieces). **Stock Alert…** sets the alert level. Below: all its purchases, sales, returns and adjustments below. The **Bought from** tab shows every supplier of that product: bills, quantity, average / lowest / highest / last rate, and how many of their thans are still in the shop (old opening stock has its own row). **Print** (A4) or **Export CSV** (Excel).

---

## 7. Cash and reports

### Cash Book (Ctrl+B)
Shows the cash that should be in the drawer: cash sales, cash receipts, refunds, cash purchases, cash supplier payments and your manual entries, with a running balance. The right side totals each type. Bank / cheque / online amounts are shown separately at the bottom (they are not in the drawer).

- **Expenses:** Type **EXPENSE (OUT)** → Head (Salary, Rent, Electricity, Tea… or type your own) → amount → remarks → **Save Entry**.
- **Money put in by the owner:** Type **CASH IN**.
- **Opening cash is automatic:** the first line (OPENING) is what was left in the drawer from before. Do not type "Opening Cash" every morning — only for new money (e.g. the very first day).
- **Cash taken out at closing** (bank, home): ADMIN → **Cash Transfer**. It shows here as CASH TRANSFER; the rest stays for tomorrow.
- **End of day:** count the drawer and type it in **Cash counted** → it says **Cash matches**, **SHORT by …** or **EXCESS of …**. **Print** gives the day summary.
- A wrong manual entry: select it → **Delete Entry** (sales, receipts etc. are corrected from their own screens).

### Salesman Report (ribbon)
Choose dates (or **Today / This Month**) → per salesman: invoices, sales, returns, **net sales** and **commission** (net sales × the Commission % set in Define Salesman). Click a salesman to see their invoices. **Print** or **Export CSV**.

---

## 8. ADMIN (owner only)

Click the **ADMIN** tab next to SALES (or Ctrl+Shift+A). It asks for an **admin user name and password** every time. Clicking **SALES** (or **Lock Admin**) closes the admin screens and locks it again.

### Admin Dashboard
Choose a day (**Today**, **◀ Day / Day ▶** with PgUp / PgDn) or From–To dates. Four cards:
- **SALES** — cash sale + credit sale, returns, net sale. Click → Sales Report.
- **CASH (in the drawer)** — left from yesterday + today's cash sale ± receipts, refunds and expenses − cash taken out = what should be in the drawer. Click → Cash Book.
- **CREDIT (udhaar)** — credit sales, credit returns, money received, and what all customers owe today. Click → credit bills.
- **PROFIT** — sale after discount − cost of the goods; then shop expenses and **net profit**. Items with no cost price get a warning (their profit would show too high).

Below: **Profit per Bill** (double-click a bill to open it) and **Profit per Product**. Profit uses the cost price on the day of the sale, so a later, dearer purchase does not change old profit.

**Example:** Monday cash sale 1,200 → CASH card 1,200. At closing, **Cash Transfer** 1,000 to Bank → 200 left. Tuesday starts with 200 by itself; Tuesday's cash sales are added to it.

### Cash Transfer (Ctrl+K on the dashboard, or ribbon)
Shows the cash in the drawer → type the **amount taken out** → **Send to** (Bank, Home, Owner, Other) → **Save Transfer**. "Left in drawer" is carried to the next day automatically.

### Sales Report
Day by day: cash sale, credit sale, returns, net. Click a day to see only its bills (**All Days** for the whole period). Tabs: **Cash Bills**, **Credit Bills**, **Returns**, with profit per bill. Double-click a bill to open it. **Export CSV** for Excel.

### Settings (stock check)
What happens when a bill needs more than the stock (e.g. 11 m in stock, 15 m typed):
- **Stop the sale** — not allowed; lower the quantity.
- **Ask each time** (default) — the counter sees "15 MTR needed, only 11 MTR in stock" and chooses Yes (sell anyway) or No (change the quantity).
- **Don't check the stock** — for goods brought to the shop without entering them in stock: sales are only recorded.

The stock is counted with what is already on the bill and with bills saved earlier. It also applies to Invoices → Edit (the bill's own quantity counts as available), held bills, Purchase Return, purchase edits and Stock Adjustment (Remove).

### Users (Logins)
Add the people who work on the counter: user name, full name, password → **Save User**. A normal user can use **every screen except ADMIN**. Tick **Admin** only for the owner. Click a user to change the password (blank = keep the old one) or untick **Active** when someone leaves. The last admin cannot be removed.

---

## 9. Safety and settings

### Backup Data (Favorites)
- **Backup Now** — saves a checked copy of all data to the backup folder (shown on screen, normally `D:\POS-Backups`).
- **Copy Selected To…** — copy a backup to a USB stick. **Do this regularly** — a backup on the same PC is lost if the PC dies.
- **Restore** — only when data is lost: type `RESTORE` to confirm. The current data is backed up first, then replaced, and the program restarts.
- When you close the program it offers a backup if none was taken today.

### More Tools (ribbon)
Bill Setup, Theme Setup and Token Print are on this one page, so the ribbon stays simple.

### Bill Setup (ribbon → More Tools)
What the customer's bill shows. The preview on the right shows a sample bill exactly as it will print.
- **Shop name** (big at the top), **Address**, **Telephone / mobile numbers** (printed as "Tel: …").
- **Top of the bill:** **Nothing**, **Shop logo** (picture in the middle), or **Payment QR code** (the QR picture on the right,
  the text "PAY BY QR" on the left — the text can be changed). Press **Choose picture...** and pick the logo file or the QR
  picture saved from your bank / JazzCash / Easypaisa app. Black on white prints best.
- **Thank-you line** at the bottom (e.g. `*Thanks For Your Visit*`).
- **Save** (Ctrl+S). **Print sample bill** (Ctrl+P) prints a sample to check the printer.
- The bill always ends with **Software By: Umer Tech 03008647649**.

**The bill (80 mm printer):** logo or QR · shop name · address · Tel · **Sale Receipt** band (Credit Sale Receipt for credit) ·
Receipt No., Date, Time, Operator Name, Sales Person (when chosen), Customer Name (Walk In Customer when empty), Mobile
(credit), Payment Type · Description / Qty / Price / Dis / Total · Item(s), Total Qty · Gross Total, Discount, **Net Total Rs.** ·
Amount Received and Cash Back (when **Cash Received (Alt+C)** is typed on the Sales Invoice) · for credit: Previous Balance,
Total Balance, Will pay by · thank-you line · Software By. Fonts: Arial and Courier New (part of Windows).

### Theme Setup (ribbon → More Tools)
Pick a colour scheme (Classic Green, Ocean Blue, Maroon, Slate Grey), see the preview → **Apply & Restart**. Saved for this computer only.

### Change Password (ribbon) · Windows Calculator (ribbon)

### Printing
Each save asks **"Print it now?"**. A **preview** opens first — click the printer icon in the preview to print. To print without preview, set `"PrintPreview": false` in `appsettings.json`; to stop the question, set `"PrintOnSave": "Always"` or `"Never"`.

---

## 10. A normal day

1. **Morning:** open the POS, log in. Check the status bar for promises due today.
2. **During the day:** Sales Invoice (F2) for every sale · Sales Return (F4) when goods come back · Receipts (F7) when customers pay · Token Print for collections · Cash Book (Ctrl+B) for every expense paid from the drawer.
3. **When stock arrives:** Purchase Entry (F11). Pay suppliers with Supplier Payment (F12).
4. **Evening:** Cash Book → Today → count the drawer → Print. Close the POS → **Yes** to the backup question. Once a week copy a backup to USB.
5. **Month end:** Stock Adjustment for the stock count · Salesman Report for commission · A/C Statements for customers who owe money · Stock Analysis (Low stock) for re-ordering.

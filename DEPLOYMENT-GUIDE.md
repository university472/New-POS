# Installing New POS on the client's laptop

A complete checklist: what to prepare, what to install, how to set up the shop's data, how to test, what to hand over,
and how to update later. Tick each step on site.

---

## 0. Before you go — decide these with the client

| Question | Why it matters |
|---|---|
| **One counter or several PCs?** | One laptop = the simple setup below. Several PCs sharing data needs SQL Server set up for the network (section 9). |
| **Thermal (80 mm) or A4 printer?** | Sets `PrintFormat`. Bring or confirm the printer and its driver. |
| **Shop name, address, phone, slip footer** | Printed on every slip. |
| **Opening figures** | Customer balances (who owes how much), supplier balances (what the shop owes), stock count and cost of every item, cash in the drawer on day one. Ask the client to prepare these lists — entering them is the biggest job. |
| **Who will use it?** | There is only **one login (admin)** at the moment — see "Known limitations". |
| **Do the screens fit their work?** | Only the Sales Invoice screen was copied from the client's video; all other screens are my design. Show them the USER-GUIDE first and note changes they want. |

### Fix these in the project first (recommended)

1. **Rebuild the package** after any change (section 1).

A new database starts **empty**: no sample products, customers or suppliers. The program adds only the units list
(THAN, MTR, GAZ, PCS…), the **admin** login and one salesman, **Counter**.

---

## 1. Prepare the package on your PC

```powershell
dotnet publish D:\New-POS\src\NewPOS\NewPOS.vbproj -c Release -r win-x64 --self-contained true -o D:\New-POS\publish
```

This makes `D:\New-POS\publish` (about 170 MB): `NewPOS.exe` + everything it needs. **The client's laptop does not need .NET installed.**

Copy to a USB stick:

| Copy | From |
|---|---|
| The whole `publish` folder (rename it `NewPOS`) | `D:\New-POS\publish` |
| `USER-GUIDE.md` (or print it / save as PDF) | `D:\New-POS\` |
| SQL Server Express installer (if the laptop may be offline) | Microsoft's "SQL Server Express" download page |
| The thermal printer's driver | printer maker's website / CD |

**Do not copy** your own `NewPOS` database or anything from `bin\Debug` — the client must start with an empty database, not your test invoices.

---

## 2. Check the client's laptop

- [ ] Windows 10 or 11, **64-bit** (Settings → System → About → "64-bit operating system").
- [ ] At least **5 GB free** on the drive you install to (SQL Server ~1–2 GB, program ~170 MB, plus room for data and backups).
- [ ] Windows date, time and **time zone** correct (invoice dates and "today" come from the PC clock).
- [ ] Region: number format uses **"." for decimals** (Pakistan English default). Settings → Time & Language → Region.
- [ ] Note the **Windows user** that the shop staff will log into — SQL Server is set up for that user (section 3).
- [ ] If there is a **D: drive**, plan to put the program and backups there (backups then go to `D:\POS-Backups`).

---

## 3. Install SQL Server Express (free)

1. Log into Windows **as the user who will run the POS** (important — that user becomes the SQL Server administrator).
2. Run the SQL Server Express installer → choose **Basic** → accept → Install.
3. When it finishes, note the **instance name**x. Basic install uses **`SQLEXPRESS`**, which matches the default setting. If it shows something else, you will change the connection string in step 6.
4. Check it runs: Start → "Services" → **SQL Server (SQLEXPRESS)** = Running, Startup type = Automatic.

*Optional:* install **SQL Server Management Studio (SSMS)** — useful for looking at data or removing sample records, not needed by the shop.

> If the staff will use a **different Windows user** than the one that installed SQL Server, that user must be given access. In SSMS (connected as the installing user): Security → Logins → New Login → *Search* the Windows user → Server Roles → tick **sysadmin** → OK. (sysadmin is needed because the program creates the database and does backups/restores.)

---

## 4. Install the program

1. Copy the `NewPOS` folder to **`D:\NewPOS`** (or `C:\NewPOS`).
   **Not** into `C:\Program Files` — Windows would stop the shop from editing `appsettings.json`.
2. Right-click `NewPOS.exe` → **Send to → Desktop (create shortcut)**. Rename the shortcut to the shop's name if you like.
3. If Windows SmartScreen says "Windows protected your PC" on first start: **More info → Run anyway** (the program is not code-signed).

---

## 5. First start and shop setup

### 5.1 Settings file (before first start)
Open `D:\NewPOS\appsettings.json` in **Notepad** and set:

```json
"ConnectionString": "Server=.\\SQLEXPRESS;Database=NewPOS;Integrated Security=True;TrustServerCertificate=True",
"ShopName": "M. ... FABRICS",
"ShopAddress": "Shop #, Market, City",
"ShopPhone": "Ph: 0300-0000000",
"InvoiceFooter": "Thank you! Goods can be exchanged within 7 days with this slip.",
"SoftwareBy": "YOUR COMPANY NAME",
"SoftwareContact": "MOB: your number",
"PrintFormat": "Thermal80",
"PrinterName": "",
"PrintPreview": true,
"PrintOnSave": "Ask",
"BackupFolder": "",
"BackupReminderOnExit": true
```

- Only change `ConnectionString` if the SQL instance name is not `SQLEXPRESS` (replace `SQLEXPRESS`; keep the double `\\`).
- Keep the quotes and commas. A broken file = the program uses defaults.

### 5.2 First start
Start New POS → it creates the **NewPOS** database by itself → log in with **admin / admin123**.
If you see "Could not connect to or set up the database": SQL Server isn't running, the instance name is wrong, or this Windows user has no SQL access (section 3).

### 5.3 Change the admin password
Ribbon → **Change Password**. Give the password to the shop owner only.

### 5.4 Printer
1. Install the thermal printer driver; print a Windows test page.
2. In the driver settings set paper width **80 mm** (or "roll paper").
3. Either make it the **default printer**, or type its exact name in `PrinterName` (Settings → Printers shows the name).
4. Test from the POS (step 6). When slips look right, set `"PrintPreview": false` so slips print immediately.

### 5.5 Salesmen, customers, suppliers
- Ribbon → **Define Salesman**: code, name, commission %.
- Favorites → **Customers**: every credit customer with **Opening Balance** = what they owe today.
- Ribbon → **Define Supplier**: every supplier with **Opening Balance** = what the shop owes today.
- Click the empty bottom row, type, Tab, then **Save**.

### 5.6 Products and opening stock
Favorites → **Products** → **+ Add New** for each item: code (or use the suggested one), barcode (scan it), name, unit, THAN/MTR for rolls, **cost price**, **sale rate**, **opening stock** = what is on the shelf today. Use **Save & New** to go fast.
*For many products:* ask me for an Excel import — typing hundreds of items by hand is slow.

### 5.7 Opening cash
**Cash Book** (Ctrl+B) → Type **CASH IN** → Head **Opening Cash** → amount in the drawer → **Save Entry**.

### 5.8 Laptop installed with an older version (it shows sample products)
Versions before 2026-11-23 added sample data (products 1001–1005, "Sample Customer A/B", "Sample Supplier",
"Salesman 2"). To empty that database, **before the first real sale**: close New POS, then in PowerShell:

```powershell
sqlcmd -S .\SQLEXPRESS -E -C -b -i D:\NewPOS\tools\clean-database.sql
```

This deletes **all** products, customers, suppliers, salesmen and bills (keeps the admin login and units), so do not
run it once the shop has real data. Then install the new version (section 8) so the samples don't come back.

---

## 6. Test before handing over (15 minutes)

- [ ] **Cash sale** (F2): scan a real barcode → Enter… → Ctrl+S → slip prints correctly (shop name, items, totals).
- [ ] **Credit sale** to a customer → Prev. Bal and Total Payable are right.
- [ ] **Sales return** (F4) against that invoice → stock goes back, balance goes down.
- [ ] **Receipt** (F7) from the customer → A/C Statement (F8) shows the right balance.
- [ ] **Purchase** (F11) of one item → stock and cost change.
- [ ] **Cash Book** (Ctrl+B) → totals match what you did.
- [ ] **Backup Now** (Favorites → Backup Data) → a `.bak` file appears in `D:\POS-Backups` (or `C:\POS-Backups`).
- [ ] **Copy Selected To…** a USB stick works.
- [ ] Close the program → backup reminder appears.
- [ ] Then **undo the test entries** — easiest: before step 6 take a backup, after testing **Restore** that backup (type `RESTORE`).

---

## 7. Hand over and train

Give the client:
- The **desktop shortcut**, the **admin password**, and the **USER-GUIDE** (printed or as PDF).
- A **USB stick for backups**, with the rule: *Backup Now + Copy to USB every evening (or at least weekly), keep the USB at home.*

Show the staff (about 1 hour):
1. Sales Invoice — barcode, name search, THAN rolls, CASH/CREDIT (F6), discount, save & print.
2. Sales Return, Receipts, Token Print.
3. Cash Book — expenses during the day, cash count at night.
4. Purchases and Supplier Payments (owner).
5. Backup to USB (owner).

---

## 8. Updating later

1. On your PC: change code → run the `dotnet publish` command again.
2. At the shop: **Backup Now + copy to USB** first.
3. Close New POS. Copy the new files over `D:\NewPOS` **but keep the shop's `appsettings.json`** (don't overwrite it).
4. Start New POS — the database is updated automatically (new tables/columns are added; data is kept). The title bar **"Updated"** date shows the new build.

---

## 9. Several PCs on a network (only if needed)

Main PC keeps SQL Server and the data; other PCs run New POS and connect to it.
1. Main PC: SQL Server Configuration Manager → SQL Server Network Configuration → enable **TCP/IP**; start **SQL Server Browser**; Windows Firewall: allow SQL Server (port 1433) and SQL Browser (UDP 1434).
2. Each PC's Windows user needs a SQL login on the main PC (section 3), or use a SQL user and password in the connection string.
3. Other PCs' `appsettings.json`: `"Server=MAINPC\\SQLEXPRESS;Database=NewPOS;…"`.
4. Backups are written by SQL Server **on the main PC**.
Test this setup carefully; it is not covered by my tests (all tests ran on one PC).

---

## 10. Known limitations — tell the client honestly

- **One login only (admin).** No separate staff users or permissions yet — everyone can see everything, including Restore and stock adjustment.
- **Screens other than Sales Invoice are my design**, built from the button names in the client's video; they may differ from the software the client used before.
- **Not tested on a real thermal printer** — only on-screen previews. Check margins and font size on the client's printer.
- **Not code-signed** — Windows may show a warning on first start.
- **SQL Server Express limit:** 10 GB of data — many years for a single shop.
- **No product import** — products are entered one by one (an Excel import can be added).

---

## 11. Quick fixes

| Problem | Fix |
|---|---|
| "Could not connect to or set up the database" | Services → SQL Server (SQLEXPRESS) running? Instance name in `ConnectionString` right? Windows user has SQL access? |
| Nothing prints / wrong printer | Printer is default, or `PrinterName` matches exactly; driver paper size 80 mm. |
| "Printer … was not found" | Same as above; or no printer installed — install one (even "Microsoft Print to PDF" for testing). |
| Backup fails "Operating system error 5" | Choose a backup folder on another drive (e.g. `D:\POS-Backups`) in Backup Data → Browse, or set `BackupFolder`. |
| Screen too small / cut off | Windows display scale 100–150 % works; the program needs at least 1280×720. |
| Forgot admin password | No reset screen yet — needs SSMS (ask me for the steps). |

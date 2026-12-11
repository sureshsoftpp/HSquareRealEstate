# H Square Real Estate – Layout Sales Manager
ASP.NET Core 8 MVC + Entity Framework Core, on **SQL Server** or **MySQL / MariaDB** (e.g. XAMPP + phpMyAdmin), built from the **H_Square_-_Eswar_Nager.xlsx** workbook.

## Run it
1. Install the .NET 8 SDK and a database server.
2. In `appsettings.json` choose the database with `Database:Provider`:
   - `"SqlServer"` – uses `ConnectionStrings:SqlServer` (SQL Server / Express / LocalDB).
   - `"MySql"` – uses `ConnectionStrings:MySql` (default: database `hsquare` on XAMPP's MariaDB, user `root`, no password).
     Set `Database:MySqlServerVersion` to your server's version (`SELECT VERSION();`).
3. `dotnet run --urls http://localhost:5000` and open the site. With `Database:AutoCreate = true` the tables are created
   and the workbook's existing rows are loaded on first start (the database itself must already exist for MySQL).
4. **Login:** `admin` / `Admin@123` (change it under *user menu ▸ Change password*, or change `DefaultAdmin` in appsettings before the first run).

Upgrading an earlier copy? The app adds the broker / multi-layout tables, columns and Layout foreign keys automatically on start.

Prefer SQL scripts? Set `Database:AutoCreate` to `false`, then
- SQL Server: run `Database/01_Schema.sql` then `02_SeedData.sql`;
- MySQL / phpMyAdmin: import `Database/MySQL_Schema.sql` into the `hsquare` database.

## Company logo
The logo shown at the top of every page (and on the login page / browser tab) is `wwwroot/images/logo.svg`.
Replace that file with your own logo, or put your file (e.g. `wwwroot/images/company-logo.png`) and set
`Company:LogoUrl` to `/images/company-logo.png`. `Company:Name` sets the name shown next to it.

## Dashboard
Open Layout (after login, or from Layout Master) shows the selected layout's dashboard: Total Income, Total Expenses,
Owner Payments, sale value, plot counts for **Available**, **Advance / Booked** (Reserved, Advance, Booked),
**In Progress** and **Sold** (sale completed), and a colour-coded visual grid of every plot (grouped by block,
with customer, broker and collection progress). Click a status card to filter the grid, or click a plot to open it.

## Roles
| Role | Access |
|---|---|
| Admin | All layouts and administration screens, including users, brokers and commissions |
| Accountant | Selected-layout finance screens, plots, sales, receipts, expenses, owner payments, project funding and reports |
| Broker | Separate login; can view only their assigned customers, customer payment details, own commissions and commission payment history |

## Income & Expense report (Reports menu)
Filters: date range, type (income/expense), category, payment mode, customer, free-text search, and an option to include owner (land) payments as expense.
Shows totals, by-category and by-month summaries and full detail. Export: **CSV, Excel (.xls), standalone HTML, Print/PDF** – all honour the current filters.
Income = customer receipts (refunds negative); Expense = Expenses sheet (+ owner payments if ticked).

## One plot = one customer
* Customer form lists only free plots (not assigned to another customer, not Sold / Cancelled / On Hold).
* Server-side check rejects a plot already assigned to another customer or already booked/sold to someone else.
* A unique database index (`UX_Customer_PlotId`) enforces it even if two people save at the same moment.
* Assigning a plot marks it *Reserved*; changing/removing it releases it back to *Available*.
* The Sales screen applies the same rule.


## Multi-layout, broker and commission modules

This version supports multiple layouts. Admin users maintain layouts under **Layout Master**. After login, Admin/Accountant selects a layout; the administration dashboard and layout-owned records are scoped to that selected Layout ID. Use **Switch Layout** to change projects.

### Broker workflow
- Admin creates a broker under **Broker Master** and sets the broker login username and temporary password.
- Admin assigns the broker to customer records using the optional Broker field. Leave it blank for a Direct Customer. Broker users creating customers are automatically assigned to their own Broker ID.
- Admin records a plot sale, then creates a plot-wise commission under **Broker Commission**. Choose Percentage or Fixed; the calculated commission is saved with the plot sale, plot, customer and broker.
- Use Record Payment for full or partial payments. The application prevents paying more than the pending amount. Admin can view the payment history.
- Brokers sign in separately and can see only their customers, those customers' payment details, their commissions and commission payment history.

### Database tables
The existing workbook tables are retained for compatibility. `PropertyLayout` is the Layouts master; `AppUser` is Users; `Broker`, `Plot`, `Customer`, `CustomerTransaction`, `PlotSale`, `BrokerCommission`, `BrokerCommissionPayment`, `OwnerPayment` and `Expense` cover the requested tables. `FinancePerson` and `FinanceTransaction` together provide the Project Funding ledger. Every layout-owned record carries `LayoutId`.

### Upgrade / run
- For an existing database, back it up first, then start the application with `Database:AutoCreate` enabled so the idempotent upgrade runs, or execute `Database/03_MultiLayoutBrokerUpgrade.sql`. Existing rows are assigned to Layout ID 1 by the upgrade script. `01_Schema.sql` is for a new database.
- On a fresh database, `Database:AutoCreate=true` creates the EF Core schema and seeds the initial `H Square Layout`.
- Change the default Admin password immediately after first login. Create broker logins from Broker Master; do not share Admin credentials.

## Layout plan (coloured plot map)
Each layout can have its own plan drawing, with every plot coloured by status:
🟩 Available · 🟧 Advance / Booked · 🟦 In Progress · 🟥 Sold · ⬜ On Hold.

1. **Upload** – *Layout Master ▸ Plan* (or *Layout Plan* in the menu). PDF, PNG, JPG or WEBP. A PDF page is converted to a
   sharp PNG in the browser (needs internet for the PDF reader). Files are stored in `App_Data/plans/` and served only to signed-in users.
2. **Mark plots** – *Plan Mapper*:
   - **Detect all plot boxes** finds every closed box and numbers them 1, 2, 3… row by row, left to right.
     Delete anything that is not a plot (e.g. the area table) and fix numbers.
   - **Click box** (W) adds one box; **Rectangle** (R) and **Polygon** (P) for boxes that are not closed / slanted plots;
     **Area** (Z) marks the park / roads as grey, non-clickable labelled areas.
   - Select (V) to renumber, drag to move, drag corner dots to reshape, Del to delete, Ctrl+Z undo, Ctrl+S save.
   - On save, each number is linked to the plot with that Plot No. (or Plot ID); missing plots are created as *Available*
     (fill in area, facing and rate in Plot Master).
3. **View** – the Dashboard shows *Plan view* / *Grid view*. Hover a plot for details (customer, mobile, broker, sale, collected,
   balance); click for a panel with actions (book, add customer, record receipt, edit). Status cards filter the plan;
   search finds a plot / customer; zoom with the wheel, pinch on phones. **Image** downloads a PNG availability chart
   (for WhatsApp); **Print / PDF** opens a print page with logo, legend and counts.
4. **Brokers** see *Layout Plan* in the Broker Portal: availability for all plots, customer details only for their own customers.

Colours change automatically: the plot status follows customer assignment (Reserved) and Plot Sales (Advance, Booked, In Progress, Sold, Cancelled).

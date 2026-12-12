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

Upgrading an earlier copy? **Back up the database first**, then start the app: it adds missing tables and columns automatically (see *Upgrade*).

Prefer SQL scripts? Set `Database:AutoCreate` to `false`, then
- SQL Server: run `Database/01_Schema.sql` then `02_SeedData.sql`;
- MySQL / phpMyAdmin: import `Database/MySQL_Schema.sql` into the `hsquare` database.

The scripts hold the base schema; the app brings it up to date (Cent, Customer and Plot Mapping, …) on its first start.

## Public website
The site address (`/`) is open to everyone, without login. Staff and agents sign in at `/Account/Login` (link in the footer); the staff dashboard is `/Home`.

| Page | Address | Shows |
|---|---|---|
| Home | `/` | Introduction, live plot map, layouts |
| Our Layouts | `/our-layouts` | All layouts; each opens with its location, interactive plot map and plot list |
| Available Plots | `/available-plots` | Every available plot, by layout and facing, sorted by number, price or size |
| About Us | `/about-us` | Company text, how to book |
| Contact Us | `/contact-us` | Enquiry form, WhatsApp, phone, email, address |

* **Which layouts:** active layouts with *Show this layout on the website* ticked in Layout Master. The map location and description are entered there too.
* **Status:** Available, Booked (reserved, advance or In Progress) and Sold; On Hold and Cancelled plots are shown as *Not available*.
* **Size and price:** from Plot Master. Price = Cent × Plot Rate per Cent, for available plots only; otherwise *Price on request*.
* **Company details:** `Company` section of `appsettings.json`: `Phone`, `WhatsApp`, `Email`, `Address`, `About`. Empty values are not shown. Without a `WhatsApp` number there are no WhatsApp buttons.
* **Enquiries** arrive under **Website Enquiries** (Admin / Accountant, all layouts) with a counter in the menu. Mark them New, Contacted or Closed.
* Public pages read data only through `Data/SiteData.cs`, which never selects customer, sale, receipt, owner or cost details. Keep it that way.
* **Before going online:** change the default admin password, and use HTTPS.

## Company logo
The logo shown at the top of every page (and on the login page / browser tab) is `wwwroot/images/logo.svg`.
Replace that file with your own logo, or put your file (e.g. `wwwroot/images/company-logo.png`) and set
`Company:LogoUrl` to `/images/company-logo.png`. `Company:Name` sets the name shown next to it.

## Dashboard
After login, Admin / Accountant always start on the Layout Selection page; the menu appears once a layout is open.
Open Layout shows the selected layout's dashboard: plot counts for **Available**, **Advance / Booked** (reserved by hand),
**In Progress** (allotted, payment pending) and **Sold** (fully paid); the layout plan or plot grid in a full-width, full-height
container (with a *Full screen* button); then Total Income, Total Expenses, Owner Payments and sale value.
Click a status card to filter the plots, or click a plot to open it.

## Roles
| Role | Access |
|---|---|
| Admin | All layouts and administration screens, including users, agents and commissions |
| Accountant | Selected-layout finance screens, plots, sales, receipts, expenses, owner payments, project funding and reports |
| Agent | Separate login; can view only their assigned customers, customer payment details, own commissions and commission payment history |

## Income & Expense report (Reports menu)
Filters: date range, type (income/expense), category, payment mode, customer, free-text search, and an option to include owner (land) payments as expense.
Shows totals, by-category and by-month summaries and full detail. Export: **CSV, Excel (.xls), standalone HTML, Print/PDF** – all honour the current filters.
Income = customer receipts (refunds negative); Expense = Expenses sheet (+ owner payments if ticked).

## Customers, plots and payments
* **Customer Master** and **Agent Master** are common to all layouts. A customer without an agent is a *Direct Customer*.
  Customer Master shows Actual, Paid, Pending and Sales Status for the selected layout.
* **Plot Master** belongs to the selected layout. *Cent* drives cent-based pricing; *Plot Rate per Cent* is only an optional guide.
* **Customer and Plot Mapping** allots one or more plots of the selected layout to a customer. Each plot is priced either
  *Cent-Based* (Cent × rate per cent) or *Fixed Amount*.
* **Customer Transactions**: choose the customer and plot, see Actual / Paid / Pending, and enter one or more payments.
  Each payment line gets its own receipt ID. Choose the type *Refund* for money returned.
* **Status rule**: an allotted plot is *In Progress*, and becomes *Sold* when receipts reach the actual sale amount.
  It follows every mapping, receipt, refund and deletion, so it cannot be set by hand while the plot is allotted.
* **One plot = one active customer**: checked on save, and enforced by the unique index `UX_PlotSale_ActivePlotId`.
* A plot without receipts or commission can be removed from a mapping. Otherwise use *Cancel allotment*: the plot becomes
  *Available* again and the receipts are kept, so a refund can be recorded.


## Multi-layout, agent and commission modules

This version supports multiple layouts. Admin users maintain layouts under **Layout Master**. After login, Admin/Accountant selects a layout; the administration dashboard and layout-owned records are scoped to that selected Layout ID. Use **Switch Layout** to change projects.

### Agent workflow
The screens say **Agent**. In the code, database tables, stored role and page addresses the same thing is still called `Broker`.
- Admin creates an agent under **Agent Master** and sets the agent's login username and temporary password.
- Admin assigns the agent to customer records using the optional Agent field. Leave it blank for a Direct Customer. Customers created by an agent are assigned to that agent automatically.
- Admin allots the plots in Customer and Plot Mapping, then adds the commission under **Agent Commission**, based on either
  - **Plot** – one plot of the customer; or
  - **Customer** – all plots of the customer in the layout, including plots mapped later. The page also shows each plot's share, split by sale amount.

  Choose Percentage (of the sale amount) or Fixed (for a customer: the total for all plots). The agent is the one set on the customer. A plot can earn commission only once, so a customer has either one customer commission or plot commissions.
- Actual commission follows the sale amounts: it is recalculated when a mapping changes, and a cancelled plot earns nothing (money already paid then shows as *Overpaid*).
- Use **Record Payment** for full or part payments to the agent. Paid is always the total of these payments; receipts from the customer do not change it. The application prevents paying more than the pending amount. A wrong payment can be deleted under *Details*.
- Agents sign in separately and can see only their customers, those customers' payment details, their commissions and commission payment history.

### Database tables
The existing workbook tables are retained for compatibility. `PropertyLayout` is the Layouts master; `AppUser` is Users; `Broker`, `Plot`, `Customer`, `CustomerTransaction`, `BrokerCommission`, `BrokerCommissionPayment`, `OwnerPayment` and `Expense` cover the requested tables. `CustomerPlotMapping` is the header and `PlotSale` the detail (one row per plot) of Customer and Plot Mapping. `FinancePerson` and `FinanceTransaction` together provide the Project Funding ledger. Every layout-owned record carries `LayoutId`; `Customer` and `Broker` do not, as they are common.

### Upgrade / run
- For an existing database, back it up first, then start the application with `Database:AutoCreate` enabled so the idempotent upgrade runs, or execute `Database/03_MultiLayoutBrokerUpgrade.sql`. Existing rows are assigned to Layout ID 1 by the upgrade script. `01_Schema.sql` is for a new database.
- Upgrade to Customer and Plot Mapping (automatic, once): Cent and rate per cent are worked out from the old sq.ft values; each old plot sale gets a mapping (Fixed Amount); a plot that was only assigned on the old customer form becomes a mapping with amount 0, so **open it and enter the selling rate**. Reserved / Advance / Booked sales become In Progress or Sold by the status rule; sales already marked Sold stay Sold until their next receipt or edit.
- On a fresh database, `Database:AutoCreate=true` creates the EF Core schema and seeds the initial `H Square Layout`.
- Change the default Admin password immediately after first login. Create agent logins from Agent Master; do not share Admin credentials.

## Layout plan (coloured plot map)
Each layout can have its own plan drawing, with every plot coloured by status:
🟩 Available · 🟧 Advance / Booked · 🟦 In Progress · 🟥 Sold · ⬜ On Hold.

1. **Upload** – *Layout Master ▸ Plan* (or *Layout Plan* in the menu). PDF, PNG, JPG or WEBP. A PDF page is converted to a
   sharp PNG in the browser (needs internet for the PDF reader). Files are stored in `App_Data/plans/`. The plan image is public when the layout is on the website, otherwise only for signed-in users.
2. **Mark plots** – *Plan Mapper*:
   - **Detect all plot boxes** finds every closed box and numbers them 1, 2, 3… row by row, left to right.
     Delete anything that is not a plot (e.g. the area table) and fix numbers.
   - **Click box** (W) adds one box; **Rectangle** (R) and **Polygon** (P) for boxes that are not closed / slanted plots;
     **Area** (Z) marks the park / roads as grey, non-clickable labelled areas.
   - Select (V) to renumber, drag to move, drag corner dots to reshape, Del to delete, Ctrl+Z undo, Ctrl+S save.
   - On save, each number is linked to the plot with that Plot No. (or Plot ID); missing plots are created as *Available*
     (fill in area, facing and rate in Plot Master).
3. **View** – the Dashboard shows *Plan view* / *Grid view*. Hover a plot for details (customer, mobile, agent, sale, collected,
   balance); click for a panel with actions (allot, add customer, record receipt, edit). Status cards filter the plan;
   search finds a plot / customer; zoom with the wheel, pinch on phones. **Image** downloads a PNG availability chart
   (for WhatsApp); **Print / PDF** opens a print page with logo, legend and counts.
4. **Agents** see *Layout Plan* in the Agent Portal for every active layout: availability for all plots, customer details only for their own customers.

Colours change automatically: the plot status follows Customer and Plot Mapping and the receipts.

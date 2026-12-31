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

The scripts hold the base schema; the app brings it up to date (Cent, Plot Booking, …) on its first start.

## Public website
The site address (`/`) is open to everyone, without login. Staff and agents sign in at `/Account/Login` (link in the footer); the staff dashboard is `/Home`.

| Page | Address | Shows |
|---|---|---|
| Home | `/` | The main project from top to bottom (the ongoing one with the most available plots), cards of the other projects, about the company |
| Our Projects | `/our-projects` | Ongoing, upcoming and completed projects |
| One project | `/our-projects/{id}` | Enquiry form, description, facilities, layout drawing, Google Map and directions, how to book |
| About Us | `/about-us` | Company text, how to book |
| Contact Us | `/contact-us` | Enquiry form, WhatsApp, address, phone, email, office map |

* **Which layouts:** layouts with *Show this layout on the website* ticked in Layout Master. Inactive layouts are hidden, except completed projects.
* **Project details:** Layout Master ▸ *Public website*: project stage (Ongoing / Upcoming / Completed), approval number, address, facilities and description. The number of plots is shown for every project, and the number available for ongoing ones. Plot lists, plot status and prices are not public.
* **Layout drawing:** the uploaded plan is shown as a picture only (no plot marks, nothing to click). Untick *Show the layout drawing on the website* to hide it. The picture at the top of the page is `wwwroot/images/hero-layout.svg`.
* **Google Map:** Layout Master ▸ *Google Map* takes a Google Maps link (also the short link shared from a phone), the *Embed a map* code, `latitude, longitude`, or an address, and shows a preview. No Google API key is needed. If it is empty, the layout address is used. The rules are in `Data/GoogleMap.cs`.
* **Company details:** Settings ▸ **Company Info** (Admin only, the same for all layouts): name, contact person, phones, WhatsApp, email, address, map, about text, bank account, UPI, GST and PAN. Empty values are not shown. Without a WhatsApp number there are no WhatsApp buttons. Until this page is saved for the first time, the `Company` section of `appsettings.json` is used; after that only its logo settings are. All pages read it through `Models/SiteInfo.cs`.
  Bank and tax details are never public: the bank account is printed only on the customer statement (when money is pending and the box is ticked), the GST number on receipts and statements, the PAN nowhere.
* **Enquiries** arrive under **Website Enquiries** (Admin / Accountant, all layouts) with a counter in the menu. Mark them New, Contacted or Closed.
  *Convert to booking* opens Plot Booking filled in from the enquiry. One save creates the customer (or uses the existing one with the same mobile number), books the plots and sets the enquiry to *Booked*.
  The link is `CustomerPlotMapping.EnquiryId`. An enquiry can be converted once; deleting the mapping sets it back to *Contacted*.
* Public pages read data only through `Data/SiteData.cs`, which never selects customer, sale, receipt, owner or cost details. Keep it that way.
* **Before going online:** change the default admin password, and use HTTPS.

## Company logo
Three pictures in `wwwroot/images`. To change the logo, replace the files:
* `logo.svg`: the full logo with the company name in it. Public website, staff and agent pages, login page, receipt and customer statement; the name is not printed again next to it.
* `logo-mark.svg`: only the pin. Staff pages on a phone, and the plan print page with the name from Company Info next to it.
* `logo-icon.svg`: the browser tab.

To use files with other names, set `Company:LogoUrl`, `Company:LogoMarkUrl` and `Company:LogoIconUrl` in `appsettings.json` (e.g. `/images/company-logo.png`).
If the company name changes in Company Info, `logo.svg` must be changed too.

## Colours and look
Staff pages, agent pages and the login page: `wwwroot/css/theme.css` (colours are at the top of the file), loaded after `site.css`. The public website uses `site.css` and `public.css` only.
*Customer Portal*, next to the user name on staff and agent pages (on small screens inside the user menu), opens the public website in a new tab.
Dates are shown as dd-MMM-yyyy everywhere (14-Dec-2026), also in the Excel, CSV and HTML files: `Fmt.Date` in the pages, `wwwroot/js/date-input.js` for the date boxes. Use a normal `<input type="date">`; the script finds it on every staff page. (Firefox shows its own format in the boxes.)

Phones and tablets: a list that is wider than the screen is shown as cards (one per row, the column name before each value, the buttons at the bottom) by `wwwroot/js/table-cards.js` with the `.table-cards` styles in `theme.css`. Below 1200px only, never when printing. Every `table.table` on a staff page takes part; add `data-cards="off"` to a table to keep it a table. On touch screens buttons and boxes are larger and boxes use 16px text, so iPhones do not zoom in.

## Dashboard
After login, Admin / Accountant always start on the Layout Selection page; the menu appears once a layout is open.
Open Layout on that page shows the selected layout's dashboard: plot counts for **Available**, **Advance / Booked** (reserved by hand),
**In Progress** (allotted, payment pending) and **Sold** (fully paid); *Customer next due*; then Total Income, Other Expenses
(without owner payments and agent commission), Owner Payments and sale value. Click a status card to see those plots in Plan / Grid View.

## Plan / Grid View
**Layout Master → Open Layout** (or the menu *Layout & Plots → Plan / Grid View*) shows the layout plan and the plot grid in a full-width,
full-height container (with a *Full screen* button). Click a status card to filter the plots, or click a plot to open it.

## Roles
| Role | Access |
|---|---|
| Admin | All layouts and administration screens, including users, agents and commissions |
| Accountant | Selected-layout finance screens, plots, sales, receipts, expenses, owner payments, project funding and reports |
| Agent | Separate login; can view only their assigned customers, customer payment details, own commissions and commission payment history |

## Reports menu
The group is closed until it is clicked. Each report has its own menu link, for the selected layout (Website Enquiries: all layouts), with search, Excel, CSV and Print / PDF.
*Income & Expense*, *Cash Book* (joint fund, with opening and running balance), *Partner Money*, *Sales*, *Customer Receipts*, *Payment Dues*, *Registrations*, *Cancellations*, *Expenses*, *Owner Payments*, *Agent Payments*, *Project Funding* and *Website Enquiries* have a date range
(From / To, or a ready period such as *This month* or *This financial year*, April to March). *Customer Balance*, *Plot Status* and *Agent Commission* show the position of today, so they have none.
All except Income & Expense are plain tables defined in `Data/ReportData.cs`; they use the same page and export.

### Income & Expense report
Filters: date range, type (income/expense), category, payment mode, customer, free-text search, and an option to leave out owner (land) payments.
Shows totals, by-category and by-month summaries and full detail. Export: **CSV, Excel (.xls), standalone HTML, Print/PDF** – all honour the current filters.
Income = customer receipts (refunds negative); Expense = expenses + owner payments + agent commission paid + extra paid to fund providers.
Without filters the totals equal those of *Partners*. Borrowed money and its return are neither income nor expense.

## Customers, plots and payments
* **Customer Master** and **Agent Master** are common to all layouts. A customer without an agent is a *Direct Customer*; only then a *Lead Source* can be selected (the list is `Lists.LeadSources`).
  Customer Master shows Actual, Paid, Pending and Sales Status for the selected layout.
* **Layout Master**: *Total Land Area* is in cent (100 cent = 1 acre); the form shows the same area in acre.
  The panel *Land details & documents* (closed until opened) keeps survey no., patta no., village, taluk, district, Sub-Registrar office, purchase document no. and registration date,
  and the land documents (sale deed, patta, EC …; PDF / JPG / PNG / WEBP, max 20 MB each, uploaded on Save). The files are in `App_Data/land/` (table `LandFile`), only Admin can open them,
  they are never on the website, and they are deleted with the layout. A layout can be added when the land is bought (status *Planning*, not on the website) and get plots later.
  *Land Cost* is the full price agreed with the land owner; the dashboard's *Balance to owner* is this less the Owner Payments. `OtherCosts` and `AgreementValue` are no longer on the form (old values are kept).
* **Automatic IDs** (Customer ID, Expense ID, Receipt ID) are given on the first save and are read only. The plot's `PlotCode` is made from the *Plot No.* and is not shown.
* **More details** on the customer and plot forms holds fields that are seldom used. It is open when one of them is filled in. The plot list shows those columns only when they have a value.
* **Plot Master** belongs to the selected layout. *Cent* drives cent-based pricing; *Plot Rate per Cent* is only an optional guide.
  **Import sizes** fills the cent and sq.ft of existing plots from an Excel (.xlsx) or CSV file with the headings *Plot No.* and *Cent* (or *Sq.Ft.*), after a preview. It never adds plots, and does not change the size of a sold or registered plot. The files are read by `Data/Sheet.cs`.
* **Plot Booking** books one or more plots of the selected layout for a customer. In the code, database tables and page addresses it is still called `CustomerPlotMapping` ("mapping" below). Each plot is priced either
  *Cent-Based* (Cent × rate per cent) or *Fixed Amount*.
* **Agreement files** (PDF, JPG, PNG or WEBP, up to 20 MB each, several per mapping) are uploaded on the mapping page and open from the mapping list.
  Only Admin / Accountant can open them. The files are in `App_Data/agreements/` (land documents in `App_Data/land/`), not in the database or in git: **include the `App_Data` folder in your backups** (the *Backup* page does).
* **Customer Transactions**: choose the customer and plot, see Actual / Paid / Pending, and enter one or more payments.
  Each payment line gets its own receipt ID. Choose the type *Refund* for money returned.
* **Receipt** (button on each payment): print, download as PDF, share the PDF, or open WhatsApp with a message for the customer. *Paid so far* and *Balance* are those right after that payment.
  The company name, address and phone come from *Company Info*. Remarks are internal and are not printed. The PDF is made in the browser and needs internet for its two libraries.
* **Customer statement** (Customer Master ▸ customer ▸ *Statement*): plots, payments, balance and unpaid due dates of the selected layout, with the same print / PDF / WhatsApp buttons (`wwwroot/js/print-doc.js`).
* **Registration**: only the registration date of each allotted plot. The registration charges are paid by the customer and are not recorded here.
  A plot with a registration date cannot be cancelled or removed from its mapping until the date is removed.
* **Status rule**: an allotted plot is *In Progress*, and becomes *Sold* when receipts reach the actual sale amount.
  It follows every mapping, receipt, refund and deletion, so it cannot be set by hand while the plot is allotted.
* **Sold = locked**: the day a plot first becomes *Sold* is stored in `PlotSale.SoldOn` and never cleared. From then on (and while a plot has a registration date) its sale amount, rate, cent,
  mapping date, agreement dates and, once fully paid, its payment plan cannot be changed, agreement files cannot be removed, and the mapping cannot be deleted. The server checks this on every save.
  Empty values can be filled in once and files can be added. Deleting or refunding a receipt does not unlock the price. To correct a wrong price, cancel the booking and book the plot again:
  the old record stays, and the money counts for the new booking. The agreement dates are shared by all plots of a mapping, so one sold plot locks them for all.
* **Receipts of sold or registered plots** can be changed or deleted only by Admin. Accountants can still add receipts and refunds.
* **Payment plan**: the agreement start and end dates are on the mapping; each plot has its own plan (advance + installments, made automatically and then editable).
  Receipts pay the oldest due date first, and what the plan does not cover is due on the agreement end date. Nothing is stored as "overdue": it is worked out in `Data/DueLedger.cs`.
* **Next payment date**: for a plot without a plan, enter only the next date and amount, when saving a receipt or under Payment Dues ▸ *Set due date*. Receipts reduce it. A date after the agreement end is an extension.
* **Alerts**: the dashboard shows payments due in the next 7 days and overdue payments, and the list *Customer next due* (late first, then by date, the first 8 plots).
* **Payment Dues**: overdue customers, payments due in the next 30 days, and all plots. *Remind* opens WhatsApp with the message ready; it is sent only when you press send.
* **One plot = one active customer**: checked on save, and enforced by the unique index `UX_PlotSale_ActivePlotId`, so it also holds when two people save at the same moment: the first one gets the plot.
  Plot Master refuses a plot number that already exists in the same layout and block, so one plot cannot be entered (and booked) twice.
* A plot without receipts or commission can be removed from a mapping. Otherwise use *Cancel booking*.
* **Cancellations** (menu: Customers & Sales; its *To refund* tab is Payments ▸ Customer Refunds) is one page with three tabs: *Cancelled bookings*, *To refund* and *Refunds paid*. A cancellation has a date, reason, cancellation charge (the part of the money you keep) and an optional date for the refund. The plot becomes
  *Available* again and all receipts are kept. *Bring the booking back* undoes a mistake while no refund was paid and the plot is still free.
* **Refunds**: what is still to be returned for cancelled bookings (received − charge − refunded) and every refund paid. A refund can be paid in parts and cannot be more than what is due.
  Each one is a customer transaction with a negative amount and prints as a *Refund Voucher*, so income is reduced only when the money is paid; the charge stays in the income.
  The dashboard shows refunds still to pay. If the same customer books the plot again, the money left (without the charge) counts for the new booking (`SalesLedger.Split`).

## Payments menu: Payment Entry and Day Book (Admin and Accountant)
All money is in one menu group. **Payment Entry** is the starting point: pick *Money In* (Customer Payment, Investor Fund) or *Money Out*
(Land Owner, Expense, Agent Commission, Customer Refund, Investor Fund Return). Each button opens the normal form with `?from=entry`; the form
keeps it in a hidden field (`Views/Shared/_FromEntry.cshtml`), and after Save or Cancel you come back to Payment Entry (`Data/EntryReturn.cs`).
Agent Commission and Customer Refund first list who is due. Customer receipts saved from here can be printed straight away on Payment Entry.
The menu lists the same pages under *Money In* / *Money Out* with plain names (Customer Payments, Land Owner Payments, Investor Fund Received / Returned, …).
**Day Book** shows every payment of one day (all pages together) with Money In, Money Out, in minus out and the total per payment mode;
◀ ▶ move by a day. Money a partner kept or paid personally is included and marked; the Cash Book report shows the joint fund only. Code: `Data/DayBook.cs`.

## Backup (Settings ▸ Backup, Admin only)
*Download backup* gives one zip: the whole database (`database.sql` for MySQL, `database.bak` for SQL Server), the `App_Data` folder and `HOW TO RESTORE.txt`.
The restore steps use a new database, so the current one is not touched. `appsettings.json` is not included. For SQL Server the database service must be on the same computer. Code: `Data/BackupService.cs`.

## Project Funding (borrowed money)
One page per layout for the fund providers: people the project borrowed from, who are paid back when the layout makes a profit.
* **Add money** adds an entry; a new person is added in the same form, as *Borrowed* or *Own money*. **Return money** records a repayment, full or part.
* *Own money* (the owner's investment, `FinancePerson.IsOwn`) is not borrowed and is listed separately. On upgrade, people with only "Own Investment" entries become own money.
* *Still to return* = borrowed money not yet returned + extra up to today not yet paid. More than that cannot be returned.
* The extra is agreed per person (Edit): a fixed amount, a one-time % of the borrowed amount, a % of the layout profit (before any extra; 0 in a loss), or simple interest % per month or per year on the borrowed money still held. A part month counts by days / 30, a part year by days / 365. The rules are in `Data/FundingLedger.cs`.
* *Return by* is an optional date; after it the person shows as *Overdue*.
* A return first reduces the borrowed money, then the extra. Choose *Only extra* for interest or profit paid while the borrowed money stays. Interest and profit share may be paid in advance.
* The page also shows the layout's profit so far (income − expenses). Borrowed money is never income; extra paid on top of it is an expense.
* Money of partners is listed separately and belongs to *Partners*.

## Partners (sharing income and expenses per layout)
One menu item with two tabs: *Shares & balance* of the selected layout (`PartnershipController`) and, for Admin only, the *Partner list* (`PartnersController`).
1. **Partner list** (Admin): the partners, common to all layouts. Name and mobile number are mandatory and unique.
2. **Shares & balance ▸ Set / Change shares** (Admin): the partners of the selected layout and their share %. The total must be 100%. A change applies to the whole layout, also to earlier entries. A partner with payments in the layout cannot be removed.
3. **Who paid / who collected:** expenses, owner payments, commission payments and customer receipts are *Joint fund*, or the own money of one partner. Choose it on the entry itself, or for many entries together on the Partners page.
4. **Record partner payment:** money a partner pays into the joint fund, or is paid from it. It is stored in Project Funding under a funding person linked to the partner. Other people there are fund providers (loans) or own money; own money counts in a balance only after it is linked to the partner (Project Funding ▸ Edit).

Calculation (`Data/PartnerLedger.cs`, always from the recorded entries, cash basis):
- Income = customer receipts less refunds. Expenses = Expenses + owner (land) payments + agent commission paid + extra paid on loans. Loans and partner money are neither income nor expense.
- Balance = income share − expense share + paid by the partner − received by the partner. Above zero the partner receives money, below zero the partner pays.
- Commission paid under Agent Commission is already included: do not enter it again under Expenses.

## Multi-layout, agent and commission modules

This version supports multiple layouts. Admin users maintain layouts under **Layout Master**. After login, Admin/Accountant selects a layout; the administration dashboard and layout-owned records are scoped to that selected Layout ID. Click the layout name at the top of the page to change projects.

### Agent workflow
The screens say **Agent**. In the code, database tables, stored role and page addresses the same thing is still called `Broker`.
- Admin creates an agent under **Agent Master** and sets the agent's login username and temporary password. *User Management* adds only Admin and Accountant users; there an agent's password can be reset, but the role cannot be changed and the login cannot be deleted.
- Admin assigns the agent to customer records using the optional Agent field. Leave it blank for a Direct Customer. Customers created by an agent are assigned to that agent automatically.
- Admin allots the plots in Plot Booking, then adds the commission under **Agent Commission**, based on either
  - **Plot** – one plot of the customer; or
  - **Customer** – all plots of the customer in the layout, including plots mapped later. The page also shows each plot's share, split by sale amount.

  Choose Percentage (of the sale amount), **₹ per cent** (the plots' cent × the rate; the plot needs its cent in Plot Master) or Fixed
  (for a customer: the total for all plots). The agent is the one set on the customer unless another agent is chosen.
  A plot earns commission only once per agent, so for one agent a customer has either one customer commission or plot commissions.
- **Two agents on one sale:** choose *Shared with another agent* when adding. The rate entered is for both together and is split 50/50:
  each agent gets their own commission (half the rate), payments, statement and pending amount; the remarks name the other agent.
  Example: ₹ 30,000 per cent on a 5.5 cent plot = ₹ 1,65,000, so ₹ 82,500 each. Each half can be edited on its own later.
  A second agent can also be added later: *Add* commission, pick the plot and choose the other agent.
- Actual commission follows the sale amounts: it is recalculated when a mapping changes, and a cancelled plot earns nothing (money already paid then shows as *Overpaid*).
- Use **Record Payment** for full or part payments to the agent. Paid is always the total of these payments; receipts from the customer do not change it. The application prevents paying more than the pending amount. A wrong payment can be deleted under *Details*.
- Agents sign in separately and can see only their customers, those customers' payment details, their commissions and commission payment history.

### Database tables
The existing workbook tables are retained for compatibility. `PropertyLayout` is the Layouts master; `AppUser` is Users; `Broker`, `Plot`, `Customer`, `CustomerTransaction`, `BrokerCommission`, `BrokerCommissionPayment`, `OwnerPayment` and `Expense` cover the requested tables. `CustomerPlotMapping` is the header and `PlotSale` the detail (one row per plot) of Plot Booking. `FinancePerson` and `FinanceTransaction` together provide the Project Funding ledger. Every layout-owned record carries `LayoutId`; `Customer` and `Broker` do not, as they are common.

### Upgrade / run
- For an existing database, back it up first, then start the application with `Database:AutoCreate` enabled so the idempotent upgrade runs, or execute `Database/03_MultiLayoutBrokerUpgrade.sql`. Existing rows are assigned to Layout ID 1 by the upgrade script. `01_Schema.sql` is for a new database.
- Upgrade to Plot Booking (automatic, once): Cent and rate per cent are worked out from the old sq.ft values; each old plot sale gets a mapping (Fixed Amount); a plot that was only assigned on the old customer form becomes a mapping with amount 0, so **open it and enter the selling rate**. Reserved / Advance / Booked sales become In Progress or Sold by the status rule; sales already marked Sold stay Sold until their next receipt or edit.
- On a fresh database, `Database:AutoCreate=true` creates the EF Core schema and seeds the initial `H Square Layout`.
- Change the default Admin password immediately after first login. Create agent logins from Agent Master; do not share Admin credentials.

## Layout plan (coloured plot map)
Each layout can have its own plan drawing, with every plot coloured by status:
🟩 Available · 🟧 Advance / Booked · 🟦 In Progress · 🟥 Sold · ⬜ On Hold.

1. **Upload** – *Layout Master ▸ Plan*. PDF, PNG, JPG or WEBP. A PDF page is converted to a
   sharp PNG in the browser (needs internet for the PDF reader). Files are stored in `App_Data/plans/`. The plan image is only for signed-in users.
2. **Mark plots** – *Plan Mapper*:
   - **Detect all plot boxes** finds every closed box and numbers them 1, 2, 3… row by row, left to right.
     Delete anything that is not a plot (e.g. the area table) and fix numbers.
   - **Click box** (W) adds one box; **Rectangle** (R) and **Polygon** (P) for boxes that are not closed / slanted plots;
     **Area** (Z) marks the park / roads as grey, non-clickable labelled areas.
   - Select (V) to renumber, drag to move, drag corner dots to reshape, Del to delete, Ctrl+Z undo, Ctrl+S save.
   - On save, each number is linked to the plot with that Plot No. (or Plot ID); missing plots are created as *Available*
     (fill in area, facing and rate in Plot Master).
3. **View** – Plan / Grid View shows *Plan view* / *Grid view*. Hover a plot for details (customer, mobile, agent, sale, collected,
   balance); click for a panel with actions (allot, add customer, record receipt, edit). Status cards filter the plan;
   search finds a plot / customer; zoom with the wheel, pinch on phones. **Image** downloads a PNG availability chart
   (for WhatsApp); **Print / PDF** opens a print page with logo, legend and counts.
4. **Agents** see *Layout Plan* in the Agent Portal for every active layout: availability for all plots, customer details only for their own customers.

Colours change automatically: the plot status follows Plot Booking and the receipts.

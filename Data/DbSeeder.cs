using HSquare.Web.Models;

namespace HSquare.Web.Data;

/// <summary>Loads the rows that already existed in the H Square workbook (runs only when the tables are empty).</summary>
public static class DbSeeder
{
    public static void EnsureAdmin(AppDbContext db, string userName, string password)
    {
        if (db.AppUsers.Any()) return;
        db.AppUsers.Add(new AppUser
        {
            UserName = userName,
            FullName = "Administrator",
            Role = Roles.Admin,
            IsActive = true,
            PasswordHash = PasswordService.Hash(password)
        });
        db.SaveChanges();
    }

    public static void Seed(AppDbContext db)
    {
        if (!db.PropertyLayouts.Any())
        {
            db.PropertyLayouts.Add(new PropertyLayout { Name = "H Square Layout", IsActive = true });
            db.SaveChanges();
        }
        var layoutId = db.PropertyLayouts.OrderBy(x => x.Id).Select(x => x.Id).First();

        if (!db.FinancePeople.Any())
        {
            db.FinancePeople.AddRange(
                new FinancePerson { LayoutId = layoutId, PersonName = "Eswari" },
                new FinancePerson { LayoutId = layoutId, PersonName = "Suresh", IsOwn = true });
            db.SaveChanges();
        }

        if (!db.FinanceTransactions.Any())
        {
            var ids = db.FinancePeople.ToDictionary(p => p.PersonName, p => p.Id);
            db.FinanceTransactions.AddRange(
                new FinanceTransaction { LayoutId = layoutId, FinancePersonId = ids["Eswari"], Date = new DateTime(2026, 10, 25), FundingSource = "Financier", AmountReceived = 4500000.00m, AmountReturned = 0.00m, TransactionType = "Received", PaymentMode = "Cash", Remarks = "Received By Thangasamy" },
                new FinanceTransaction { LayoutId = layoutId, FinancePersonId = ids["Eswari"], Date = new DateTime(2026, 10, 27), FundingSource = "Financier", AmountReceived = 2000000.00m, AmountReturned = 0.00m, TransactionType = "Received", PaymentMode = "Cash", Remarks = "Received by Suresh in chennai" },
                new FinanceTransaction { LayoutId = layoutId, FinancePersonId = ids["Eswari"], Date = new DateTime(2026, 10, 27), FundingSource = "Financier", AmountReceived = 1500000.00m, AmountReturned = 0.00m, TransactionType = "Received", PaymentMode = "Cash", Remarks = "Received by Thangasamy" },
                new FinanceTransaction { LayoutId = layoutId, FinancePersonId = ids["Eswari"], Date = new DateTime(2026, 10, 28), FundingSource = "Financier", AmountReceived = 1000000.00m, AmountReturned = 0.00m, TransactionType = "Received", PaymentMode = "Bank Transfer", Remarks = "Transferred to Malathi" },
                new FinanceTransaction { LayoutId = layoutId, FinancePersonId = ids["Eswari"], Date = new DateTime(2026, 10, 29), FundingSource = "Financier", AmountReceived = 1000000.00m, AmountReturned = 0.00m, TransactionType = "Received", PaymentMode = "Bank Transfer", Remarks = "Transferred to Malathi" },
                new FinanceTransaction { LayoutId = layoutId, FinancePersonId = ids["Suresh"], Date = new DateTime(2026, 10, 29), FundingSource = "Own Investment", AmountReceived = 100000.00m, AmountReturned = 0.00m, TransactionType = "Received", PaymentMode = "Cash", Remarks = "Cash to Malathi" });
            db.SaveChanges();
        }

        if (!db.OwnerPayments.Any())
        {
            db.OwnerPayments.AddRange(
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 27), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 500000.00m, PaidTo = "Malathi", PaidBy = "Charlet Priyadharshini", Remarks = "PNB H Squre Account to SBI Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 27), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 100000.00m, PaidTo = "Malathi", PaidBy = "Charlet Priyadharshini", Remarks = "PNB H Squre Account to SBI Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 28), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 1000000.00m, PaidTo = "Malathi", PaidBy = "Kuttima", Remarks = "To SBI Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 28), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 1000000.00m, PaidTo = "Malathi", PaidBy = "Thangasamy", Remarks = "Thangasamy TMB to Malathi TMB account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 29), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 500000.00m, PaidTo = "Malathi", PaidBy = "Charlet Priyadharshini", Remarks = "PNB H Squre Account to TMB Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 29), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 500000.00m, PaidTo = "Malathi", PaidBy = "Charlet Priyadharshini", Remarks = "PNB H Squre Account to TMB Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 29), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 1000000.00m, PaidTo = "Malathi", PaidBy = "Kuttima", Remarks = "To SBI Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 30), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 300000.00m, PaidTo = "Malathi", PaidBy = "Nalan Sowmi", Remarks = "To SBI Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 30), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 500000.00m, PaidTo = "Malathi", PaidBy = "Charlet Priyadharshini", Remarks = "PNB H Squre Account to SBI Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 30), PaymentType = "Advance", PaymentMode = "Bank Transfer", ReferenceUtr = null, Amount = 100000.00m, PaidTo = "Malathi", PaidBy = "Charlet Priyadharshini", Remarks = "PNB H Squre Account to SBI Malathi Account" },
                new OwnerPayment { LayoutId = layoutId, Date = new DateTime(2026, 10, 31), PaymentType = "Advance", PaymentMode = "Cash", ReferenceUtr = null, Amount = 5500000.00m, PaidTo = "Malathi", PaidBy = "Suresh, Samuthrapandi, Jestin", Remarks = "Unique Force office,  Chandrasekhar, Chennai" });
            db.SaveChanges();
        }

        if (!db.Expenses.Any())
        {
            db.Expenses.AddRange(
                new Expense { LayoutId = layoutId, ExpenseCode = "EXP001", Date = new DateTime(2026, 10, 21), LayoutName = "H Square Layout", Description = "Legal", Category = "Legal", Vendor = "Jeyamary", PaymentMode = "UPI", ReferenceBillNo = "UPI", Amount = 25000.00m, PaidBy = "Charlet Priyadharshini", Remarks = "Legal Openion 1st Payment" },
                new Expense { LayoutId = layoutId, ExpenseCode = "EXP002", Date = new DateTime(2026, 10, 23), LayoutName = "H Square Layout", Description = "Legal", Category = "Legal", Vendor = "Jeyamary", PaymentMode = "UPI", ReferenceBillNo = "UPI", Amount = 25000.00m, PaidBy = "Charlet Priyadharshini", Remarks = "Legal Openion 2nd Payment" },
                new Expense { LayoutId = layoutId, ExpenseCode = "EXP003", Date = new DateTime(2026, 10, 30), LayoutName = "H Square Layout", Description = "Train Ticket – VLY to MS", Category = "Travel", Vendor = "IRCTC", PaymentMode = "Online Payment", ReferenceBillNo = "Bank Transfer", Amount = 2750.00m, PaidBy = "Suresh", Remarks = "VLY to MS.Samuthira Pandi and Jestin. Travel for initial Advance to Land Owner in Chennai." },
                new Expense { LayoutId = layoutId, ExpenseCode = "EXP004", Date = new DateTime(2026, 10, 31), LayoutName = "H Square Layout", Description = "Train Ticket – MS to VLY", Category = "Travel", Vendor = "IRCTC", PaymentMode = "Online Payment", ReferenceBillNo = "Bank Transfer", Amount = 1150.00m, PaidBy = "Suresh", Remarks = "MS to VLY.Samuthira Pandi and Jestin. Travel for initial Advance to Land Owner in Chennai." },
                new Expense { LayoutId = layoutId, ExpenseCode = "EXP005", Date = new DateTime(2026, 11, 4), LayoutName = "H Square Layout", Description = "Legal", Category = "Legal", Vendor = "Jeyamary", PaymentMode = "UPI", ReferenceBillNo = "UPI", Amount = 23000.00m, PaidBy = "Suresh", Remarks = "Legal Openion Final Payment" },
                new Expense { LayoutId = layoutId, ExpenseCode = "EXP006", Date = new DateTime(2026, 11, 4), LayoutName = "H Square Layout", Description = "Legal Coordination & Support Expenses", Category = "Legal", Vendor = "Samuthira Pandi", PaymentMode = "Online Payment", ReferenceBillNo = "Bank Transfer", Amount = 5000.00m, PaidBy = "Suresh", Remarks = "Samuthira Pandi and Jestin. Support for legal activities, including travel, lawyer follow-ups and other legal-related coordination expenses. Supporting documents available." });
            db.SaveChanges();
        }
    }
}

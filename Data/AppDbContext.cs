using HSquare.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<PropertyLayout> PropertyLayouts { get; set; }
    public DbSet<FinancePerson> FinancePeople { get; set; }
    public DbSet<FinanceTransaction> FinanceTransactions { get; set; }
    public DbSet<OwnerPayment> OwnerPayments { get; set; }
    public DbSet<Plot> Plots { get; set; }
    public DbSet<Customer> Customers { get; set; }
    public DbSet<CustomerPlotMapping> CustomerPlotMappings { get; set; }
    public DbSet<MappingFile> MappingFiles { get; set; }
    public DbSet<LandFile> LandFiles { get; set; }
    public DbSet<PlotSale> PlotSales { get; set; }
    public DbSet<PlotInstallment> PlotInstallments { get; set; }
    public DbSet<CustomerTransaction> CustomerTransactions { get; set; }
    public DbSet<Expense> Expenses { get; set; }

    public DbSet<AppUser> AppUsers { get; set; }
    public DbSet<Broker> Brokers { get; set; }
    public DbSet<BrokerCommission> BrokerCommissions { get; set; }
    public DbSet<BrokerCommissionPayment> BrokerCommissionPayments { get; set; }
    public DbSet<Enquiry> Enquiries { get; set; }
    public DbSet<Partner> Partners { get; set; }
    public DbSet<LayoutPartner> LayoutPartners { get; set; }
    public DbSet<CompanyInfo> CompanyInfos { get; set; }

    /// <summary>
    /// When two people save the same records at the same moment, the database may stop one of them (deadlock). EF hides that DbUpdateException inside
    /// an InvalidOperationException; it is passed on as DbUpdateException, so the pages show their normal "could not save" message.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try { return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
        catch (InvalidOperationException e) when (e.InnerException is DbUpdateException inner) { throw new DbUpdateException(inner.Message, e); }
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>().ToTable("AppUser");
        b.Entity<Broker>().ToTable("Broker");
        b.Entity<BrokerCommission>().ToTable("BrokerCommission");
        b.Entity<BrokerCommissionPayment>().ToTable("BrokerCommissionPayment");
        b.Entity<Enquiry>().ToTable("Enquiry");
        b.Entity<CompanyInfo>().ToTable("CompanyInfo");
        b.Entity<Partner>().ToTable("Partner");
        b.Entity<LayoutPartner>().ToTable("LayoutPartner");
        b.Entity<LayoutPartner>().HasIndex(x => new { x.LayoutId, x.PartnerId }).IsUnique().HasDatabaseName("UX_LayoutPartner_Layout_Partner");
        b.Entity<LayoutPartner>().HasOne(x => x.Layout).WithMany().HasForeignKey(x => x.LayoutId);
        b.Entity<LayoutPartner>().HasOne(x => x.Partner).WithMany(x => x.Layouts).HasForeignKey(x => x.PartnerId);
        b.Entity<AppUser>().HasIndex(x => x.UserName).IsUnique().HasDatabaseName("UX_AppUser_UserName");

        // One plot can have one active customer only (enforced in the database too).
        // (MySQL unique indexes already ignore NULLs; SQL Server needs an explicit filter.)
        var sqlServer = Database.IsSqlServer();
        var plotIdx = b.Entity<PlotSale>().HasIndex(x => x.ActivePlotId).IsUnique().HasDatabaseName("UX_PlotSale_ActivePlotId");
        if (sqlServer) plotIdx.HasFilter("[ActivePlotId] IS NOT NULL");
        b.Entity<CustomerPlotMapping>().ToTable("CustomerPlotMapping");
        b.Entity<MappingFile>().ToTable("MappingFile");
        b.Entity<MappingFile>().HasOne(x => x.Mapping).WithMany(x => x.Files).HasForeignKey(x => x.MappingId);
        b.Entity<PlotInstallment>().ToTable("PlotInstallment");
        b.Entity<PlotInstallment>().HasOne(x => x.PlotSale).WithMany().HasForeignKey(x => x.PlotSaleId);
        b.Entity<PlotSale>().HasOne(x => x.Mapping).WithMany(x => x.Sales).HasForeignKey(x => x.MappingId);
        b.Entity<PropertyLayout>().ToTable("PropertyLayout");
        b.Entity<LandFile>().ToTable("LandFile");
        b.Entity<LandFile>().HasOne(x => x.Layout).WithMany(l => l.LandFiles).HasForeignKey(x => x.LayoutId);
        b.Entity<FinancePerson>().ToTable("FinancePerson");
        b.Entity<FinanceTransaction>().ToTable("FinanceTransaction");
        b.Entity<OwnerPayment>().ToTable("OwnerPayment");
        b.Entity<Plot>().ToTable("Plot");
        b.Entity<Customer>().ToTable("Customer");
        b.Entity<PlotSale>().ToTable("PlotSale");
        b.Entity<CustomerTransaction>().ToTable("CustomerTransaction");
        b.Entity<Expense>().ToTable("Expense");
        var brokerUserIdx = b.Entity<Broker>().HasIndex(x => x.AppUserId).IsUnique().HasDatabaseName("UX_Broker_AppUserId");
        if (sqlServer) brokerUserIdx.HasFilter("[AppUserId] IS NOT NULL");
        b.Entity<Customer>().HasOne(x => x.Broker).WithMany().HasForeignKey(x => x.BrokerId).HasConstraintName("FK_Customer_BrokerId");
        // Mobile is mandatory on the forms, but records saved before that rule may have none and must still load.
        b.Entity<Customer>().Property(x => x.Mobile).IsRequired(false);
        b.Entity<Broker>().Property(x => x.Mobile).IsRequired(false);
        b.Entity<BrokerCommission>().HasOne(x => x.PlotSale).WithMany().HasForeignKey(x => x.PlotSaleId);
        b.Entity<BrokerCommission>().HasOne(x => x.Broker).WithMany().HasForeignKey(x => x.BrokerId);
        b.Entity<BrokerCommissionPayment>().HasOne(x => x.BrokerCommission).WithMany(x => x.Payments).HasForeignKey(x => x.BrokerCommissionId);

        b.Entity<Plot>().HasIndex(x => new { x.LayoutId, x.PlotCode }).IsUnique().HasDatabaseName("UX_Plot_Layout_PlotCode");
        b.Entity<FinancePerson>().HasIndex(x => new { x.LayoutId, x.PersonName }).IsUnique().HasDatabaseName("UX_FinancePerson_Layout_PersonName");

        // Layout Master (parent) -> Plot Master and every other layout-owned table (children).
        b.Entity<Plot>().HasOne(x => x.Layout).WithMany(l => l.Plots).HasForeignKey(x => x.LayoutId);
        b.Entity<CustomerPlotMapping>().HasOne(x => x.Layout).WithMany().HasForeignKey(x => x.LayoutId);
        // (Customer and Broker are common to all layouts and have no LayoutId.)
        foreach (var t in new[] { typeof(PlotSale), typeof(CustomerTransaction), typeof(OwnerPayment), typeof(Expense),
                                  typeof(FinancePerson), typeof(FinanceTransaction), typeof(BrokerCommission), typeof(BrokerCommissionPayment) })
            b.Entity(t).HasOne(typeof(PropertyLayout)).WithMany().HasForeignKey("LayoutId");

        // No cascading deletes: money records must never disappear silently.
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

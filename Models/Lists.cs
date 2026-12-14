namespace HSquare.Web.Models;

// Dropdown values (taken from the workbook's data validations where they existed; the rest are sensible defaults - edit freely).
public static class Lists
{
    public static readonly string[] PaymentModes = new[] { "Cash", "UPI", "Bank Transfer", "Online Payment", "Cheque", "Card", "Other" };
    public static readonly string[] ExpenseCategories = new[] { "Legal", "Registration", "Land Development", "Road Work", "EB/Water", "Marketing", "Commission", "Office", "Travel", "Salary", "Tax", "Other" };
    // Statuses that may be set by hand in Plot Master. "In Progress" and "Sold" come from Customer and Plot Mapping + receipts.
    public static readonly string[] ManualPlotStatuses = new[] { "Available", "Reserved", "On Hold", "Cancelled" };
    // Plots with these statuses cannot be allotted.
    public static readonly string[] BlockedPlotStatuses = new[] { "Sold", "On Hold", "Cancelled" };

    // Dashboard groups: Available | Advance / Booked | In Progress | Sold (sale completed).
    public static readonly string[] AdvanceBookedStatuses = new[] { "Reserved", "Advance", "Booked" };
    public static string PlotGroup(string status) => status switch
    {
        null or "" or "Available" => "Available",
        "Reserved" or "Advance" or "Booked" => "Advance / Booked",
        "In Progress" => "In Progress",
        "Sold" => "Sold",
        _ => "On Hold / Cancelled"
    };
    public static readonly string[] LayoutStatuses = new[] { "Planning", "Approval Pending", "Approved", "Development", "For Sale", "Completed", "On Hold", "Closed" };
    // Sections of the public website, in the order shown.
    public const string Ongoing = "Ongoing", Upcoming = "Upcoming", Completed = "Completed";
    public static readonly string[] ProjectStages = new[] { Ongoing, Upcoming, Completed };
    public static readonly string[] FundingSources = new[] { "Financier", "Own Investment", "Partner", "Loan", "Other" };
    public static readonly string[] OwnerPaymentTypes = new[] { "Advance", "Part Payment", "Final Payment", "Registration", "Other" };
    // Plot registration charges are paid by the customer and are not our income, so they are not a receipt type.
    public static readonly string[] CustomerTxnTypes = new[] { "Booking Advance", "Installment", "Final Payment", "Refund", "Other" };
    // Suggestions only: any other reason can be typed.
    public static readonly string[] CancelReasons = new[] { "Customer changed their mind", "Customer could not pay", "Bank loan not approved", "Changed to another plot", "Payment overdue", "Booked by mistake" };
    // How a direct customer came to us. A customer of an agent has none. "Website" is set by Convert to booking.
    public const string Website = "Website";
    public static readonly string[] LeadSources = new[] { Website, "Facebook / Instagram", "Google", "WhatsApp", "Newspaper", "Site Board / Banner", "Friend / Relative", "Walk-in", "Other" };
    public static readonly string[] IdProofTypes = new[] { "Aadhaar", "PAN", "Passport", "Voter ID", "Driving License", "Other" };
    public static readonly string[] Facings = new[] { "East", "West", "North", "South", "North-East", "North-West", "South-East", "South-West" };
    public static readonly string[] PlotTypes = new[] { "Residential", "Commercial", "Corner", "Other" };
}

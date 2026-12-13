using System.ComponentModel.DataAnnotations;

namespace HSquare.Web.Models;

/// <summary>
/// An enquiry sent from the public website. Layout and plot are kept as plain values (no foreign keys),
/// so a visitor's enquiry can never stop staff from deleting a plot.
/// </summary>
public class Enquiry : IEntity
{
    public const string New = "New";
    public const string Contacted = "Contacted";
    public const string Closed = "Closed";
    /// <summary>Set only by Convert to booking (see CustomerPlotMapping.EnquiryId), never by hand.</summary>
    public const string Booked = "Booked";
    /// <summary>Statuses that staff choose.</summary>
    public static readonly string[] Statuses = { New, Contacted, Closed };

    public int Id { get; set; }
    public DateTime CreatedOn { get; set; } = DateTime.Now;
    [Required, StringLength(150)] public string Name { get; set; }
    [Required, StringLength(20)] public string Mobile { get; set; }
    [StringLength(150)] public string Email { get; set; }
    public int? LayoutId { get; set; }
    [StringLength(150)] public string LayoutName { get; set; }
    public int? PlotId { get; set; }
    [StringLength(100)] public string PlotLabel { get; set; }
    [StringLength(1000)] public string Message { get; set; }
    /// <summary>Checked on save, so that two people cannot convert the same enquiry at the same moment.</summary>
    [Required, StringLength(20), ConcurrencyCheck] public string Status { get; set; } = New;
    [StringLength(500)] public string StaffNote { get; set; }
}

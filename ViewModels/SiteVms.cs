using System.ComponentModel.DataAnnotations;

namespace HSquare.Web.ViewModels;

/// <summary>A plot as anyone may see it. Never add customer, sale or collection details here.</summary>
public class PublicPlot
{
    public int Id { get; set; }
    public int LayoutId { get; set; }
    public string LayoutName { get; set; }
    public string Label { get; set; }
    public string Name { get; set; }
    public string Block { get; set; }
    public string Type { get; set; }
    public string Dimensions { get; set; }
    public decimal? AreaSqFt { get; set; }
    public decimal? Cent { get; set; }
    public string Facing { get; set; }
    public decimal? RoadWidthFt { get; set; }
    /// <summary>Cent x rate per cent from Plot Master. Only for available plots; null = price on request.</summary>
    public decimal? Price { get; set; }
    /// <summary>Available, Booked, Sold or Not available.</summary>
    public string Group { get; set; }
    public string Shape { get; set; }
}

public class PublicLayout
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Location { get; set; }
    public string About { get; set; }
    public string MapLocation { get; set; }
    public string PlanImagePath { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Zones { get; set; }
    public DateTime? PlanUpdatedOn { get; set; }
    public List<PublicPlot> Plots { get; set; } = new();

    public bool HasPlan => !string.IsNullOrEmpty(PlanImagePath) && Width > 0 && Height > 0;
    public int Count(string group) => Plots.Count(p => p.Group == group);
    public string MapQuery => string.IsNullOrWhiteSpace(MapLocation) ? Location : MapLocation;
}

public class AvailablePlotsVm
{
    public List<PublicLayout> Layouts { get; set; }
    public List<string> Facings { get; set; }
    public List<PublicPlot> Plots { get; set; }
    public int Total { get; set; }
    public int Page { get; set; }
    public int Pages { get; set; }
    public int? LayoutId { get; set; }
    public string Facing { get; set; }
    public string Sort { get; set; }
}

public class EnquiryForm
{
    [Required(ErrorMessage = "Enter your name."), StringLength(150)]
    public string Name { get; set; }
    [Required(ErrorMessage = "Enter your mobile number.")]
    [RegularExpression(@"^\+?[0-9][0-9 \-]{8,15}[0-9]$", ErrorMessage = "Enter a valid mobile number, for example 98765 43210.")]
    public string Mobile { get; set; }
    [EmailAddress(ErrorMessage = "Enter a valid email address, or leave it empty."), StringLength(150)]
    public string Email { get; set; }
    public int? LayoutId { get; set; }
    public int? PlotId { get; set; }
    [StringLength(1000, ErrorMessage = "Keep the message under 1000 characters.")]
    public string Message { get; set; }
    /// <summary>Hidden from people. Only spam robots fill it in.</summary>
    public string Website { get; set; }
}

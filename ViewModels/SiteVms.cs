using System.ComponentModel.DataAnnotations;
using HSquare.Web.Models;

namespace HSquare.Web.ViewModels;

/// <summary>A layout as anyone may see it. Never add plot marks, plot status, customer, sale, owner or cost details here.</summary>
public class PublicProject
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Location { get; set; }
    public string Address { get; set; }
    /// <summary>Ongoing, Upcoming or Completed.</summary>
    public string Stage { get; set; }
    public string ApprovalNo { get; set; }
    public string Amenities { get; set; }
    public string About { get; set; }
    public string MapLocation { get; set; }
    public int PlotCount { get; set; }
    public int AvailableCount { get; set; }
    /// <summary>The plan drawing may be shown, as a picture only.</summary>
    public bool HasPlan { get; set; }
    public int? PlanWidth { get; set; }
    public int? PlanHeight { get; set; }
    public DateTime? PlanUpdatedOn { get; set; }

    public string StageCss => "stage-" + Stage.ToLowerInvariant();
    public string AddressText => First(Address, Location);
    /// <summary>What Google Maps is asked for, or null when no place is known.</summary>
    public string MapPlace => First(MapLocation, Address, Location);
    public bool ShowAvailable => Stage == Lists.Ongoing && AvailableCount > 0;
    public string[] AmenityList => (Amenities ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Bootstrap icon for a facility typed by staff. More special words come first ("street light" before "street").</summary>
    public static string FacilityIcon(string facility)
    {
        foreach (var (words, icon) in Icons)
            if (words.Any(w => facility.Contains(w, StringComparison.OrdinalIgnoreCase))) return icon;
        return "bi-check2-circle";
    }

    private static readonly (string[] Words, string Icon)[] Icons =
    {
        (new[] { "light", "lamp" }, "bi-lightbulb"), (new[] { "electric", "power", "current", "EB " }, "bi-lightning-charge"),
        (new[] { "drain", "sewage" }, "bi-water"), (new[] { "water", "bore", "well" }, "bi-droplet"),
        (new[] { "park", "garden", "tree", "green" }, "bi-tree"), (new[] { "play", "sport", "gym" }, "bi-dribbble"),
        (new[] { "compound", "gate", "fenc", "secur", "wall" }, "bi-shield-check"), (new[] { "camera", "cctv" }, "bi-camera-video"),
        (new[] { "bus" }, "bi-bus-front"), (new[] { "railway", "train" }, "bi-train-front"), (new[] { "hospital", "clinic" }, "bi-hospital"),
        (new[] { "school", "college" }, "bi-mortarboard"), (new[] { "temple", "church", "mosque" }, "bi-bank"), (new[] { "shop", "market" }, "bi-shop"),
        (new[] { "road", "street", "highway" }, "bi-signpost-split"), (new[] { "approv", "patta", "document", "loan" }, "bi-file-earmark-check")
    };

    private static string First(params string[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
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
    [StringLength(1000, ErrorMessage = "Keep the message under 1000 characters.")]
    public string Message { get; set; }
    /// <summary>Hidden from people. Only spam robots fill it in.</summary>
    public string Website { get; set; }
}

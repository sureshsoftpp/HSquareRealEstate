using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class PropertyLayout : IEntity
{
    public int Id { get; set; }
    public bool IsActive { get; set; } = true;

    [Required]
    [StringLength(150)]
    public string Name { get; set; }
    [StringLength(150)]
    public string Location { get; set; }
    [StringLength(150)]
    public string OwnerName { get; set; }
    [StringLength(100)]
    public string OwnerContact { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? TotalLandArea { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal LandPurchaseCost { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal OtherCosts { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal AgreementValue { get; set; }
    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime? AgreementDate { get; set; }
    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime? AgreementEndDate { get; set; }
    [StringLength(100)]
    public string Status { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }

    // Public website. Only active layouts are ever shown.
    public bool ShowOnWebsite { get; set; } = true;
    [StringLength(1000)] public string WebsiteText { get; set; }
    /// <summary>"latitude, longitude" or a full address for the map. Empty = Location is used.</summary>
    [StringLength(200)] public string MapLocation { get; set; }

    // Layout plan (uploaded image, or page 1 of an uploaded PDF rendered to PNG) and its non-plot areas.
    [StringLength(300)] public string PlanImagePath { get; set; }
    [StringLength(300)] public string PlanOriginalPath { get; set; }
    public int? PlanWidth { get; set; }
    public int? PlanHeight { get; set; }
    /// <summary>JSON: [{"label":"PARK","points":[[x,y],...]}] with x/y as fractions (0-1) of the image size.</summary>
    public string PlanZones { get; set; }
    public DateTime? PlanUpdatedOn { get; set; }
    [NotMapped] public bool HasPlan => !string.IsNullOrEmpty(PlanImagePath) && PlanWidth > 0 && PlanHeight > 0;

    public ICollection<Plot> Plots { get; set; }

    [NotMapped] public decimal TotalInvestment => LandPurchaseCost + OtherCosts;
}

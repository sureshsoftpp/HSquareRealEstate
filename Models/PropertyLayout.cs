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
    /// <summary>In cent (100 cent = 1 acre).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? TotalLandArea { get; set; }
    /// <summary>Full price agreed with the land owner ("Land Cost" on the form).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal LandPurchaseCost { get; set; }
    /// <summary>Not on the form any more; old values are kept.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal OtherCosts { get; set; }
    /// <summary>Not on the form any more. Used only for a layout without a Land Cost.</summary>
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

    // Land details: from the purchase deed and the patta. All optional; the documents are LandFiles.
    [StringLength(300)] public string SurveyNo { get; set; }
    [StringLength(100)] public string PattaNo { get; set; }
    [StringLength(100)] public string Village { get; set; }
    [StringLength(100)] public string Taluk { get; set; }
    [StringLength(100)] public string District { get; set; }
    /// <summary>Registration number of our purchase deed, e.g. 1234/2026.</summary>
    [StringLength(100)] public string PurchaseDocNo { get; set; }
    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime? PurchaseRegDate { get; set; }
    [StringLength(150)] public string SubRegistrarOffice { get; set; }
    public ICollection<LandFile> LandFiles { get; set; }

    // Public website (see SiteData for what visitors get).
    public bool ShowOnWebsite { get; set; } = true;
    /// <summary>The plan drawing as a picture only: no plot marks, status or customers.</summary>
    public bool ShowPlanOnWebsite { get; set; } = true;
    /// <summary>One of Lists.ProjectStages. Null (older records) = Ongoing.</summary>
    [StringLength(20)] public string ProjectStage { get; set; }
    [StringLength(500)] public string Address { get; set; }
    [StringLength(150)] public string ApprovalNo { get; set; }
    /// <summary>One per line.</summary>
    [StringLength(1000)] public string Amenities { get; set; }
    [StringLength(1000)] public string WebsiteText { get; set; }
    /// <summary>"latitude, longitude" or an address for Google Maps. Empty = Address, then Location, is used.</summary>
    [StringLength(200)] public string MapLocation { get; set; }
    /// <summary>What is typed or pasted on the form; GoogleMap turns it into MapLocation on save.</summary>
    [NotMapped, StringLength(4000)] public string MapInput { get => _mapInput ?? MapLocation; set => _mapInput = value; }
    private string _mapInput;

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

    [NotMapped] public decimal OwnerPrice => LandPurchaseCost > 0 ? LandPurchaseCost : AgreementValue;
}

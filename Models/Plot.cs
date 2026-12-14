using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HSquare.Web.Models;

public class Plot : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    /// <summary>Unique in the layout. Set by PlotsController from the plot number, not entered by the user.</summary>
    [Required, BindNever, ValidateNever]
    [StringLength(100)]
    public string PlotCode { get; set; }
    [StringLength(100)]
    public string PlotNo { get; set; }
    [StringLength(150)]
    public string PlotName { get; set; }
    [StringLength(100)]
    public string Block { get; set; }
    [StringLength(100)]
    public string PlotType { get; set; }
    /// <summary>Length x breadth as text, e.g. "30 x 40 ft". Shown on the website.</summary>
    [StringLength(100)]
    public string Dimensions { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal AreaSqFt { get; set; }
    /// <summary>Plot extent in cents (1 cent = 435.6 sq.ft). Used by the cent-based price calculation.</summary>
    [Column(TypeName = "decimal(18,3)")]
    [Range(0, 1000000)]
    public decimal? Cent { get; set; }
    [StringLength(100)]
    public string Facing { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? RoadWidthFt { get; set; }
    /// <summary>Optional guide rate. The selling rate is entered when the plot is allotted (Customer and Plot Mapping).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? RatePerCent { get; set; }
    [StringLength(100)]
    public string Status { get; set; }
    [StringLength(500)]
    public string Notes { get; set; }

    /// <summary>Outline of this plot on the layout plan. JSON [[x,y],...], x/y as fractions (0-1) of the plan image size.</summary>
    public string PlanShape { get; set; }
    [NotMapped] public string Label => string.IsNullOrWhiteSpace(PlotNo) ? PlotCode : PlotNo;

    public PropertyLayout Layout { get; set; }
    public ICollection<PlotSale> Sales { get; set; }
    [NotMapped] public decimal? ReferencePrice => Cent * RatePerCent;
}

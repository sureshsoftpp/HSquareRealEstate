using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class Plot : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    [Required]
    [StringLength(100)]
    public string PlotCode { get; set; }
    [StringLength(100)]
    public string PlotNo { get; set; }
    [StringLength(100)]
    public string Block { get; set; }
    [StringLength(100)]
    public string PlotType { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal AreaSqFt { get; set; }
    [StringLength(100)]
    public string Facing { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? RoadWidthFt { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? RatePerSqFt { get; set; }
    [StringLength(100)]
    public string Status { get; set; }
    [StringLength(500)]
    public string Notes { get; set; }

    /// <summary>Outline of this plot on the layout plan. JSON [[x,y],...], x/y as fractions (0-1) of the plan image size.</summary>
    public string PlanShape { get; set; }
    [NotMapped] public string Label => string.IsNullOrWhiteSpace(PlotNo) ? PlotCode : PlotNo;

    public PropertyLayout Layout { get; set; }
    public ICollection<PlotSale> Sales { get; set; }
    [NotMapped] public decimal? ReferencePrice => RatePerSqFt.HasValue ? AreaSqFt * RatePerSqFt.Value : (decimal?)null;
}

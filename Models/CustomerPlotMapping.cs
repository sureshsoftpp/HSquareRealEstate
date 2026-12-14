using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>Customer and Plot Mapping header: one customer, one layout, one or more plots (<see cref="PlotSale"/> rows).</summary>
public class CustomerPlotMapping : IEntity
{
    public int Id { get; set; }
    public int LayoutId { get; set; }
    public int CustomerId { get; set; }
    [Column(TypeName = "date")]
    public DateTime MappingDate { get; set; } = DateTime.Today;
    /// <summary>Agreement period. Whatever the payment plan does not cover is due on the end date.</summary>
    [Column(TypeName = "date")]
    public DateTime? AgreementStart { get; set; }
    [Column(TypeName = "date")]
    public DateTime? AgreementEnd { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }
    [StringLength(100)]
    public string CreatedBy { get; set; }
    public DateTime? CreatedOn { get; set; }
    /// <summary>The website enquiry this booking came from. A plain value without a foreign key, like the layout and plot of <see cref="Enquiry"/>.</summary>
    public int? EnquiryId { get; set; }

    [NotMapped] public string Code => $"BOOK{Id:000}";

    public PropertyLayout Layout { get; set; }
    public Customer Customer { get; set; }
    public ICollection<PlotSale> Sales { get; set; } = new List<PlotSale>();
    /// <summary>The agreement files.</summary>
    public ICollection<MappingFile> Files { get; set; } = new List<MappingFile>();
}

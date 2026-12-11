using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class PlotSale : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    public int PlotId { get; set; }
    public int CustomerId { get; set; }
    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime SaleDate { get; set; } = DateTime.Today;
    [Column(TypeName = "decimal(18,2)")]
    public decimal NegotiatedPrice { get; set; }
    [StringLength(100)]
    public string Status { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }

    public Plot Plot { get; set; }
    public Customer Customer { get; set; }
}

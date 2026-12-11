using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class Customer : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    [StringLength(100)]
    public string CustomerCode { get; set; }
    public int? PlotId { get; set; }
    public int? BrokerId { get; set; }
    public Broker Broker { get; set; }
    [Required]
    [StringLength(150)]
    public string Name { get; set; }
    [StringLength(100)]
    public string Mobile { get; set; }
    [StringLength(500)]
    public string Address { get; set; }
    [StringLength(100)]
    public string IdProofType { get; set; }
    [StringLength(100)]
    public string IdProof { get; set; }
    [StringLength(100)]
    public string LeadSource { get; set; }
    [StringLength(500)]
    public string Notes { get; set; }
    [StringLength(100)]
    public string CreatedBy { get; set; }
    public DateTime? CreatedOn { get; set; }

    public Plot Plot { get; set; }
    public ICollection<PlotSale> Sales { get; set; }
    public ICollection<CustomerTransaction> Transactions { get; set; }
    [NotMapped] public decimal SaleValue => Sales?.Where(s => s.Status != "Cancelled").Sum(s => s.NegotiatedPrice) ?? 0;
    [NotMapped] public decimal Collected => Transactions?.Sum(t => t.Amount) ?? 0;
    [NotMapped] public decimal Outstanding => SaleValue - Collected;
}

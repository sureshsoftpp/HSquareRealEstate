using System.ComponentModel.DataAnnotations;

namespace HSquare.Web.Models;

/// <summary>Common to all layouts. Plots are linked through Customer and Plot Mapping (<see cref="PlotSale"/>).</summary>
public class Customer : IEntity
{
    public int Id { get; set; }

    [StringLength(100)]
    public string CustomerCode { get; set; }
    /// <summary>Null = Direct Customer.</summary>
    public int? BrokerId { get; set; }
    public Broker Broker { get; set; }
    [Required(ErrorMessage = "Enter the customer name.")]
    [StringLength(150)]
    public string Name { get; set; }
    /// <summary>Mandatory on the form; the column stays nullable for older records (see AppDbContext).</summary>
    [Required(ErrorMessage = "Enter the mobile number.")]
    [StringLength(100)]
    public string Mobile { get; set; }
    [StringLength(500)]
    public string Address { get; set; }
    [StringLength(100)]
    public string IdProofType { get; set; }
    [StringLength(100)]
    public string IdProof { get; set; }
    /// <summary>One of Lists.LeadSources. Direct customers only: empty when there is an agent.</summary>
    [StringLength(100)]
    public string LeadSource { get; set; }
    [StringLength(500)]
    public string Notes { get; set; }
    [StringLength(100)]
    public string CreatedBy { get; set; }
    public DateTime? CreatedOn { get; set; }

    public ICollection<PlotSale> Sales { get; set; }
    public ICollection<CustomerTransaction> Transactions { get; set; }
}

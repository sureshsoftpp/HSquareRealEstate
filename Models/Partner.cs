using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>Partner Master: common to all layouts. The share in a layout is in <see cref="LayoutPartner"/>.</summary>
public class Partner : IEntity
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Enter the partner name."), StringLength(150)] public string Name { get; set; }
    [Required(ErrorMessage = "Enter the mobile number."), StringLength(100)] public string Mobile { get; set; }
    [StringLength(150)] public string Email { get; set; }
    [StringLength(500)] public string Address { get; set; }
    [StringLength(500)] public string Remarks { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<LayoutPartner> Layouts { get; set; }
}

/// <summary>A partner's share of the income and expenses of one layout. The shares of a layout always total 100.</summary>
public class LayoutPartner : IEntity
{
    public int Id { get; set; }
    public int LayoutId { get; set; }
    public int PartnerId { get; set; }
    [Column(TypeName = "decimal(5,2)")] public decimal SharePercent { get; set; }

    public PropertyLayout Layout { get; set; }
    public Partner Partner { get; set; }
}

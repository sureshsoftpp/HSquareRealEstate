using System.ComponentModel.DataAnnotations;

namespace HSquare.Web.Models;

/// <summary>Common to all layouts: a broker can bring customers to any layout.</summary>
public class Broker : IEntity
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Enter the agent name."), StringLength(150)] public string Name { get; set; }
    /// <summary>Mandatory on the form; the column stays nullable for older records (see AppDbContext).</summary>
    [Required(ErrorMessage = "Enter the mobile number."), StringLength(100)] public string Mobile { get; set; }
    [StringLength(150)] public string Email { get; set; }
    [StringLength(500)] public string Address { get; set; }
    public int? AppUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public AppUser AppUser { get; set; }
}

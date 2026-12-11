using System.ComponentModel.DataAnnotations;

namespace HSquare.Web.Models;

public class AppUser : IEntity
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string UserName { get; set; }

    [StringLength(150)]
    public string FullName { get; set; }

    [Required, StringLength(500)]
    public string PasswordHash { get; set; }

    [Required, StringLength(100)]
    public string Role { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedOn { get; set; } = DateTime.Now;
}

using System.ComponentModel.DataAnnotations;

namespace HSquare.Web.ViewModels;

public class UserFormVm
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string UserName { get; set; }

    [StringLength(150)]
    public string FullName { get; set; }

    [Required]
    public string Role { get; set; }

    public bool IsActive { get; set; } = true;

    [DataType(DataType.Password)]
    public string Password { get; set; }
}

public class ChangePasswordVm
{
    [Required, DataType(DataType.Password)]
    public string CurrentPassword { get; set; }

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string NewPassword { get; set; }

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; }
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>A land document (sale deed, patta, EC …; PDF or photo) of a <see cref="PropertyLayout"/>. The file itself is in App_Data/land.</summary>
public class LandFile
{
    public int Id { get; set; }
    public int LayoutId { get; set; }
    /// <summary>Name shown on screen, from the uploaded file.</summary>
    [Required, StringLength(200)]
    public string FileName { get; set; }
    /// <summary>Path inside App_Data.</summary>
    [Required, StringLength(200)]
    public string StoredPath { get; set; }
    public long SizeBytes { get; set; }
    [StringLength(100)]
    public string UploadedBy { get; set; }
    public DateTime UploadedOn { get; set; } = DateTime.Now;

    [NotMapped] public string SizeText => SizeBytes >= 1024 * 1024 ? $"{SizeBytes / 1024m / 1024m:0.0} MB" : $"{Math.Max(1, SizeBytes / 1024)} KB";

    public PropertyLayout Layout { get; set; }
}

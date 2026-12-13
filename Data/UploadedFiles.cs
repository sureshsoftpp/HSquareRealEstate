using System.Text;

namespace HSquare.Web.Data;

/// <summary>
/// Uploaded files: the type is read from the content, never from the file name. Files are kept in App_Data,
/// which is not served by the web server; a controller action checks the login and sends the file.
/// </summary>
public static class UploadedFiles
{
    public static string Root(IWebHostEnvironment env) => Path.Combine(env.ContentRootPath, "App_Data");

    /// <summary>.pdf, .png, .jpg or .webp, or null for anything else.</summary>
    public static async Task<string> DetectAsync(IFormFile f) => await IsPdfAsync(f) ? ".pdf" : await DetectImageAsync(f);

    public static async Task<string> DetectImageAsync(IFormFile f)
    {
        var h = await Head(f, 12);
        if (h.Length >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return ".png";
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
        if (h.Length >= 12 && Encoding.ASCII.GetString(h, 0, 4) == "RIFF" && Encoding.ASCII.GetString(h, 8, 4) == "WEBP") return ".webp";
        return null;
    }

    private static async Task<bool> IsPdfAsync(IFormFile f) => Encoding.ASCII.GetString(await Head(f, 5)) == "%PDF-";

    private static async Task<byte[]> Head(IFormFile f, int n)
    {
        var buf = new byte[n];
        await using var s = f.OpenReadStream();
        var read = await s.ReadAtLeastAsync(buf, n, throwOnEndOfStream: false);
        return buf[..read];
    }

    /// <summary>Saves the file as App_Data/{rel}.</summary>
    public static async Task SaveAsync(IWebHostEnvironment env, string rel, IFormFile f)
    {
        var full = Path.Combine(Root(env), rel);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        await using var fs = File.Create(full);
        await f.CopyToAsync(fs);
    }

    /// <summary>The full path of a stored file inside App_Data/{folder}, or null when it is outside that folder or missing.</summary>
    public static string Find(IWebHostEnvironment env, string folder, string rel)
    {
        if (string.IsNullOrEmpty(rel)) return null;
        var root = Path.GetFullPath(Path.Combine(Root(env), folder)) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(Root(env), rel));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full) ? full : null;
    }

    public static void Delete(IWebHostEnvironment env, string folder, string rel)
    {
        try { if (Find(env, folder, rel) is { } full) File.Delete(full); } catch (IOException) { /* in use: leave it */ }
    }

    public static string ContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png", ".jpg" => "image/jpeg", ".webp" => "image/webp", ".pdf" => "application/pdf", _ => "application/octet-stream"
    };
}

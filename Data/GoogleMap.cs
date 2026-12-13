using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace HSquare.Web.Data;

/// <summary>
/// Google Maps without an API key: turns whatever the admin copied from Google Maps (share link, "Embed a map" code,
/// coordinates or an address) into the text stored in PropertyLayout.MapLocation, and builds the map addresses.
/// </summary>
public static class GoogleMap
{
    private const int MaxLength = 200;   // PropertyLayout.MapLocation
    private const string Number = @"-?\d{1,3}(?:\.\d+)?";
    private const string NoPlace = "No place was found in this link. In Google Maps, right-click the place, click the numbers at the top of the menu to copy them, and paste them here.";

    private static readonly Regex Coordinates = new($@"^\(?\s*({Number})\s*,\s*\+?({Number})\s*\)?$");
    private static readonly Regex GoogleHost = new(@"^(www\.|maps\.)?google\.(com|[a-z]{2}|co\.[a-z]{2}|com\.[a-z]{2})$", RegexOptions.IgnoreCase);
    private static readonly string[] ShortHosts = { "maps.app.goo.gl", "goo.gl", "share.google" };

    // Only used for short links. Redirects are followed by hand, so that only Google addresses are ever opened.
    private static readonly HttpClient Http = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(8) };

    public static string EmbedUrl(string place) => "https://www.google.com/maps?q=" + Uri.EscapeDataString(place) + "&z=15&output=embed";
    public static string OpenUrl(string place) => "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(place);
    public static string DirectionsUrl(string place) => "https://www.google.com/maps/dir/?api=1&destination=" + Uri.EscapeDataString(place);

    /// <summary>The text to store ("latitude, longitude" or an address; null when empty), or an error message.</summary>
    public static async Task<(string Place, string Error)> ResolveAsync(string input)
    {
        var text = (input ?? "").Trim();
        if (text == "") return (null, null);

        if (text.Contains("<iframe", StringComparison.OrdinalIgnoreCase))
        {
            var src = Regex.Match(text, "src\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
            if (!src.Success) return (null, NoPlace);
            text = WebUtility.HtmlDecode(src.Groups[1].Value);
        }

        // The phone app shares "Place name https://maps.app.goo.gl/…".
        var link = Regex.Match(text, @"https?://\S+", RegexOptions.IgnoreCase);
        if (link.Success) text = link.Value;
        else if (Regex.IsMatch(text, @"^((www\.|maps\.)?google\.[a-z.]+/|maps\.app\.goo\.gl/|goo\.gl/)", RegexOptions.IgnoreCase)) text = "https://" + text;
        else return Checked(text);

        return Uri.TryCreate(text, UriKind.Absolute, out var uri) ? await FromLink(uri) : (null, NoPlace);
    }

    private static async Task<(string, string)> FromLink(Uri uri)
    {
        for (var i = 0; i < 6; i++)
        {
            var isShort = ShortHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
            if (!isShort && !GoogleHost.IsMatch(uri.Host)) return (null, "This is not a Google Maps link.");
            if (!isShort && FindPlace(uri) is { } place) return Checked(place);

            try
            {
                var https = new UriBuilder(uri) { Scheme = "https", Port = 443 }.Uri;
                using var response = await Http.GetAsync(https, HttpCompletionOption.ResponseHeadersRead);
                var next = response.Headers.Location;
                if (next == null) return (null, NoPlace);
                uri = next.IsAbsoluteUri ? next : new Uri(https, next);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                return (null, "The link could not be opened. Check the internet connection, or paste the coordinates from Google Maps instead.");
            }
        }
        return (null, NoPlace);
    }

    /// <summary>The place in a full Google Maps address, the exact pin first.</summary>
    private static string FindPlace(Uri uri)
    {
        // Other Google pages (search, share.google) also have a "q", but it is not a place.
        if (!uri.Host.StartsWith("maps.", StringComparison.OrdinalIgnoreCase) && !uri.AbsolutePath.StartsWith("/maps", StringComparison.OrdinalIgnoreCase)) return null;
        var url = uri.AbsoluteUri;

        var pin = Regex.Matches(url, $"!3d({Number})!4d({Number})").LastOrDefault();
        if (pin != null) return pin.Groups[1].Value + "," + pin.Groups[2].Value;

        foreach (var name in new[] { "q", "query", "destination", "daddr", "ll" })
        {
            var value = Regex.Match(uri.Query, $"[?&]{name}=([^&]+)");
            if (value.Success) return Decode(value.Groups[1].Value);
        }

        var search = Regex.Match(uri.AbsolutePath, "/maps/search/([^/]+)");
        if (search.Success) return Decode(search.Groups[1].Value);

        var view = Regex.Match(url, $"/@({Number}),({Number})");
        if (view.Success) return view.Groups[1].Value + "," + view.Groups[2].Value;

        var embed = Regex.Match(url, $"!2d({Number})!3d({Number})");   // embed code: longitude first
        if (embed.Success) return embed.Groups[2].Value + "," + embed.Groups[1].Value;

        var named = Regex.Match(uri.AbsolutePath, "/maps/place/([^/]+)");
        return named.Success ? Decode(named.Groups[1].Value) : null;
    }

    private static string Decode(string s) => Uri.UnescapeDataString(s.Replace('+', ' ')).Trim();

    private static (string, string) Checked(string place)
    {
        var m = Coordinates.Match(place);
        if (m.Success)
        {
            var lat = decimal.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var lng = decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (Math.Abs(lat) > 90 || Math.Abs(lng) > 180) return (null, "These coordinates are not valid. Enter latitude, longitude, for example 8.3826, 77.6118.");
            return (lat.ToString("0.######", CultureInfo.InvariantCulture) + ", " + lng.ToString("0.######", CultureInfo.InvariantCulture), null);
        }
        if (!place.Any(char.IsLetter)) return (null, "Enter a Google Maps link, latitude and longitude, or an address.");
        return place.Length > MaxLength ? (null, $"The map address is too long (max {MaxLength} characters). Paste the coordinates from Google Maps instead.") : (place, null);
    }
}

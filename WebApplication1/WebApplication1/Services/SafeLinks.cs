namespace WebApplication1.Services;

/// <summary>
/// Guards links that come from imported data. Notice.WebAddress is rendered as an &lt;a href&gt;; only absolute
/// http/https URLs are allowed so a crafted import row (for example "javascript:...") can never become a clickable script.
/// </summary>
public static class SafeLinks
{
    public static bool IsHttpUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url)
        && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u)
        && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps);
}

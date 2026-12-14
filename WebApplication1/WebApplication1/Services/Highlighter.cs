using System.Net;
using System.Text;
using Microsoft.AspNetCore.Html;

namespace WebApplication1.Services;

/// <summary>
/// Wraps search terms in &lt;mark&gt; so users can see why a result matched. Every piece of source text is
/// HTML-encoded first; only the &lt;mark&gt; tags themselves are raw markup.
/// </summary>
public static class Highlighter
{
    public static IHtmlContent Highlight(string? text, IReadOnlyCollection<string> terms)
    {
        if (string.IsNullOrEmpty(text)) return HtmlString.Empty;
        var ranges = Ranges(text, terms);
        if (ranges.Count == 0) return new HtmlString(WebUtility.HtmlEncode(text));
        var sb = new StringBuilder();
        var pos = 0;
        foreach (var (start, end) in ranges)
        {
            sb.Append(WebUtility.HtmlEncode(text[pos..start]));
            sb.Append("<mark>").Append(WebUtility.HtmlEncode(text[start..end])).Append("</mark>");
            pos = end;
        }
        sb.Append(WebUtility.HtmlEncode(text[pos..]));
        return new HtmlString(sb.ToString());
    }

    /// <summary>
    /// A short extract of long text centred on the first matched term (or its start when nothing matches),
    /// with the terms highlighted.
    /// </summary>
    public static IHtmlContent Snippet(string? text, IReadOnlyCollection<string> terms, int length = 160)
    {
        if (string.IsNullOrWhiteSpace(text)) return HtmlString.Empty;
        text = text.Trim();
        if (text.Length <= length) return Highlight(text, terms);
        var first = Ranges(text, terms).Select(r => r.Start).DefaultIfEmpty(0).First();
        var start = Math.Max(0, Math.Min(first - length / 3, text.Length - length));
        // Do not cut a word in half at either end.
        if (start > 0) { var sp = text.IndexOf(' ', start); if (sp >= 0 && sp < first) start = sp + 1; }
        var end = Math.Min(text.Length, start + length);
        if (end < text.Length) { var sp = text.LastIndexOf(' ', end); if (sp > start) end = sp; }
        var part = text[start..end];
        return new HtmlString((start > 0 ? "…" : "") + Highlight(part, terms) + (end < text.Length ? "…" : ""));
    }

    /// <summary>Non-overlapping, sorted, case-insensitive match ranges for all terms.</summary>
    private static List<(int Start, int End)> Ranges(string text, IReadOnlyCollection<string> terms)
    {
        var found = new List<(int Start, int End)>();
        foreach (var t in terms.Where(t => t.Length >= 2).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var i = 0;
            while ((i = text.IndexOf(t, i, StringComparison.OrdinalIgnoreCase)) >= 0) { found.Add((i, i + t.Length)); i += t.Length; }
        }
        found.Sort();
        var merged = new List<(int Start, int End)>();
        foreach (var r in found)
        {
            if (merged.Count > 0 && r.Start <= merged[^1].End) merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, r.End));
            else merged.Add(r);
        }
        return merged;
    }
}

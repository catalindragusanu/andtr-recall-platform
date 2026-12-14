using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Services;

public class NoticeSearchQuery
{
    public string? Q { get; set; }
    public string? RecallClass { get; set; }
    public string? Company { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    /// <summary>date_desc (default), date_asc, class_asc, class_desc</summary>
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
}

public class NoticeSearchResult
{
    public List<Notice> Items { get; init; } = [];
    public int Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public bool UsedFuzzy { get; init; }
    /// <summary>True when the user entered From after To; the two dates were swapped instead of returning nothing.</summary>
    public bool DatesSwapped { get; init; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public class NoticeSearchService(ApplicationDbContext db)
{
    public const int PageSize = 15;
    public const int MaxQueryLength = 100;

    public async Task<NoticeSearchResult> SearchAsync(NoticeSearchQuery q, CancellationToken ct = default)
    {
        var query = db.Notices.AsNoTracking().AsQueryable();

        if (q.RecallClass is "1" or "2" or "3") query = query.Where(n => n.RecallClass == q.RecallClass);
        if (!string.IsNullOrWhiteSpace(q.Company))
        {
            var c = Escape(q.Company.Trim());
            query = query.Where(n => EF.Functions.Like(n.FirmName!, $"%{c}%", "\\"));
        }
        // Date range is inclusive on both ends and applies to the FDA centre classification date.
        // A reversed range (From after To) is a typing slip, not an empty search: swap it and tell the user.
        var swapped = false;
        if (q.From is { } f && q.To is { } t && f.Date > t.Date) { (q.From, q.To) = (t, f); swapped = true; }
        if (q.From is { } from) query = query.Where(n => n.CenterClassificationDate >= from.Date);
        if (q.To is { } to) query = query.Where(n => n.CenterClassificationDate <= to.Date);

        var usedFuzzy = false;
        var terms = Tokens(q.Q);
        if (terms.Count > 0)
        {
            var exact = ApplyExact(query, terms);
            if (await exact.AnyAsync(ct)) query = exact;
            else
            {
                // Bounded typo tolerance: only when the exact search found nothing.
                var ids = await FuzzyIdsAsync(query, terms, ct);
                usedFuzzy = true;
                query = query.Where(n => ids.Contains(n.NoticeId));
            }
        }

        var total = await query.CountAsync(ct);
        var ordered = q.Sort switch
        {
            "date_asc" => query.OrderBy(n => n.CenterClassificationDate == null).ThenBy(n => n.CenterClassificationDate),
            "class_asc" => query.OrderBy(n => n.RecallClass == null).ThenBy(n => n.RecallClass).ThenByDescending(n => n.CenterClassificationDate),
            "class_desc" => query.OrderBy(n => n.RecallClass == null).ThenByDescending(n => n.RecallClass).ThenByDescending(n => n.CenterClassificationDate),
            _ => query.OrderBy(n => n.CenterClassificationDate == null).ThenByDescending(n => n.CenterClassificationDate),
        };
        // NoticeId as final tie-break makes paging stable across requests.
        var lastPage = Math.Max(1, (int)Math.Min(100_000, ((long)total + PageSize - 1) / PageSize));
        var page = Math.Clamp(q.Page, 1, lastPage); // never past the last page; keeps (page-1)*PageSize inside int range
        var items = await ordered.ThenBy(n => n.NoticeId).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);
        return new NoticeSearchResult { Items = items, Total = total, Page = page, PageSize = PageSize, UsedFuzzy = usedFuzzy, DatesSwapped = swapped };
    }

    // Every term must appear in at least one searchable field (AND across terms).
    private static IQueryable<Notice> ApplyExact(IQueryable<Notice> query, List<string> terms)
    {
        foreach (var t in terms)
        {
            var p = $"%{Escape(t)}%";
            query = query.Where(n =>
                EF.Functions.Like(n.TradeName!, p, "\\") || EF.Functions.Like(n.ProductDescription!, p, "\\") ||
                EF.Functions.Like(n.FirmName!, p, "\\") || EF.Functions.Like(n.RecallNumber, p, "\\") ||
                EF.Functions.Like(n.ProductCodeName!, p, "\\") || EF.Functions.Like(n.ManufacturerRecallReason!, p, "\\"));
        }
        return query;
    }

    private static async Task<List<int>> FuzzyIdsAsync(IQueryable<Notice> query, List<string> terms, CancellationToken ct)
    {
        var rows = await query.Select(n => new { n.NoticeId, n.TradeName, n.FirmName, n.ProductCodeName, n.ProductDescription, n.RecallNumber, n.ManufacturerRecallReason }).ToListAsync(ct);
        var matches = new List<int>();
        foreach (var r in rows)
        {
            var words = Words(r.TradeName).Concat(Words(r.FirmName)).Concat(Words(r.ProductCodeName)).Concat(Words(r.ProductDescription)).Concat(Words(r.RecallNumber)).Concat(Words(r.ManufacturerRecallReason)).ToHashSet();
            if (terms.All(t => IsNearAny(words, t))) matches.Add(r.NoticeId);
        }
        return matches;
    }

    private static bool IsNearAny(HashSet<string> words, string term)
    {
        var max = MaxDistance(term);
        if (max == 0) return words.Any(w => w.Contains(term));
        return words.Any(w => w.Contains(term) || (Math.Abs(w.Length - term.Length) <= max && Distance(w, term) <= max));
    }

    /// <summary>Terms under 4 chars are never fuzzy; 4–7 allow one edit; longer allow two.</summary>
    public static int MaxDistance(string term) => term.Length < 4 ? 0 : term.Length < 8 ? 1 : 2;

    private static readonly char[] Separators = [' ', ',', '.', '-', '/', '(', ')', ';', ':', '\n', '\r', '\t', '"'];

    /// <summary>The lower-case search terms (at most six) used for matching and for highlighting results.</summary>
    public static List<string> Tokens(string? q)
    {
        if (string.IsNullOrWhiteSpace(q)) return [];
        var text = q.Length > MaxQueryLength ? q[..MaxQueryLength] : q;
        return text.ToLowerInvariant().Split(Separators, StringSplitOptions.RemoveEmptyEntries).Take(6).ToList();
    }

    private static IEnumerable<string> Words(string? text) =>
        (text ?? "").ToLowerInvariant().Split(Separators, StringSplitOptions.RemoveEmptyEntries);

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

    /// <summary>Optimal string alignment distance: insert, delete, substitute, or swap two adjacent letters each cost 1.</summary>
    public static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }
}

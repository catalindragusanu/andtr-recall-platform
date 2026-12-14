using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Services;

/// <summary>A notice similar to another one, with the reasons shown to the user as chips.</summary>
public record SimilarNotice(Notice Notice, int Score, IReadOnlyList<string> Reasons);

/// <summary>A notice suggested for a project, with the project keywords it matched.</summary>
public record NoticeSuggestion(Notice Notice, int Score, IReadOnlyList<string> MatchedKeywords);

/// <summary>
/// "Similar notices" and "suggested notices for a project". Both work the same way: a bounded SQL pre-filter
/// (product code / regulation / firm equality or LIKE on a few keywords, capped row count) followed by
/// in-memory scoring on the small candidate set. Only light columns are loaded.
/// </summary>
public class SimilarityService(ApplicationDbContext db)
{
    public const int MaxCandidates = 300;
    public const int MaxKeywords = 8;
    public const int MinTokenLength = 3;

    // Scores for "similar notices": the product code is the strongest signal.
    public const int SameProductCode = 10, SameRegulation = 5, SameFirm = 4, PerSharedWord = 2, MaxSharedWords = 4;

    private static readonly char[] Separators =
        [' ', ',', '.', '-', '/', '(', ')', ';', ':', '\n', '\r', '\t', '"', '\'', '&', '+', '[', ']', '{', '}', '|', '*', '#', '!', '?', '®', '™'];

    /// <summary>Words that say nothing about what a device is (grammar words and generic catalogue terms).</summary>
    public static readonly IReadOnlySet<string> StopWords = new HashSet<string>(StringComparer.Ordinal)
    {
        "a", "an", "and", "the", "of", "for", "with", "without", "in", "on", "to", "by", "or", "from", "at", "as", "is", "are", "be",
        "its", "it", "that", "this", "which", "not", "also", "may", "can", "has", "have", "was", "were", "will", "each", "only",
        "into", "under", "over", "more", "per", "via", "all", "any", "other", "various", "new", "non", "use", "used", "using",
        "system", "device", "kit", "set", "model", "type", "unit", "series", "product", "accessory", "accessories",
        "assembly", "part", "item", "catalog", "lot", "number", "code", "size", "version", "general", "medical",
        "demo", "project", "review", "customer", "our", "their", "they", "them", "these", "those", "such",
        // plural forms that the light stemmer leaves alone
        "accessorie", "kits", "sets", "units", "types", "parts", "items", "lots",
    };

    // ---------- tokens ----------

    /// <summary>Lower-cased words of a text, split on punctuation and whitespace.</summary>
    public static IEnumerable<string> Words(string? text) =>
        (text ?? "").ToLowerInvariant().Split(Separators, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Very light plural folding ("screws" → "screw", but "bypass" stays) so singular and plural match.</summary>
    public static string Stem(string w) => w.Length > 4 && w.EndsWith('s') && !w.EndsWith("ss") ? w[..^1] : w;

    /// <summary>
    /// Meaningful words as written (lower-cased): no stop words, no short tokens, no tokens that are mostly digits
    /// (model numbers, dates). Singular/plural duplicates are kept once. Compare them with <see cref="Stem"/>.
    /// </summary>
    public static List<string> Keywords(string? text) =>
        Words(text)
            .Where(w => w.Length >= MinTokenLength && !StopWords.Contains(w) && !StopWords.Contains(Stem(w)) && w.Any(char.IsLetter) && w.Count(char.IsDigit) * 2 < w.Length)
            .DistinctBy(Stem).ToList();

    private static HashSet<string> StemSet(params string?[] texts) => texts.SelectMany(Words).Select(Stem).ToHashSet();

    /// <summary>A keyword matches a word if they are equal, or the word is the keyword plus a short ending ("catheter" → "catheterization" does not).</summary>
    private static bool Matches(HashSet<string> words, string keyword) => MatchesStem(words, Stem(keyword));

    private static bool MatchesStem(HashSet<string> words, string keyword) =>
        words.Contains(keyword) || (keyword.Length >= 5 && words.Any(w => w.Length - keyword.Length is > 0 and <= 3 && w.StartsWith(keyword, StringComparison.Ordinal)));

    // ---------- similar notices ----------

    /// <summary>Up to <paramref name="take"/> other notices, most similar first. The notice itself is never returned.</summary>
    public async Task<List<SimilarNotice>> SimilarAsync(Notice notice, int take = 8, CancellationToken ct = default)
    {
        var words = Keywords($"{notice.TradeName} {notice.ProductCodeName}")
            .OrderByDescending(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).Take(6).ToList();
        string? pc = Blank(notice.ProductCode), reg = Blank(notice.RegulationNumber), firm = Blank(notice.FirmName);
        if (pc is null && reg is null && firm is null && words.Count == 0) return [];

        var filters = new List<Expression<Func<Notice, bool>>>();
        if (pc is not null) filters.Add(n => n.ProductCode == pc);
        if (reg is not null) filters.Add(n => n.RegulationNumber == reg);
        if (firm is not null) filters.Add(n => n.FirmName == firm);
        foreach (var w in words)
        {
            var p = $"%{Escape(Stem(w))}%";
            filters.Add(n => EF.Functions.Like(n.TradeName!, p, "\\") || EF.Functions.Like(n.ProductCodeName!, p, "\\"));
        }

        var id = notice.NoticeId;
        var candidates = await Light(db.Notices.AsNoTracking().Where(n => n.NoticeId != id).Where(AnyOf(filters))
                // Strongest signals first so the candidate cap never cuts them off.
                .OrderByDescending(n => pc != null && n.ProductCode == pc)
                .ThenByDescending(n => reg != null && n.RegulationNumber == reg)
                .ThenByDescending(n => n.CenterClassificationDate).ThenBy(n => n.NoticeId)
                .Take(MaxCandidates)).ToListAsync(ct);

        // When the product code matches, both share the product code name, so only trade-name words say anything more.
        var tradeWords = Keywords(notice.TradeName);
        var scored = new List<SimilarNotice>();
        foreach (var c in candidates)
        {
            var score = 0;
            var reasons = new List<string>();
            if (pc is not null && Same(c.ProductCode, pc)) { score += SameProductCode; reasons.Add("Same product code"); }
            if (reg is not null && Same(c.RegulationNumber, reg)) { score += SameRegulation; reasons.Add("Same regulation"); }
            if (firm is not null && Same(c.FirmName, firm)) { score += SameFirm; reasons.Add("Same firm"); }
            var samePc = pc is not null && Same(c.ProductCode, pc);
            var theirs = samePc ? StemSet(c.TradeName) : StemSet(c.TradeName, c.ProductCodeName);
            var shared = (samePc ? tradeWords : words).Where(w => Matches(theirs, w)).OrderBy(w => w, StringComparer.Ordinal).Take(MaxSharedWords).ToList();
            if (shared.Count > 0) { score += shared.Count * PerSharedWord; reasons.Add("Similar name: " + string.Join(", ", shared)); }
            if (score > 0) scored.Add(new SimilarNotice(c, score, reasons));
        }
        return scored.OrderByDescending(s => s.Score).ThenBy(s => ClassRank(s.Notice.RecallClass))
            .ThenByDescending(s => s.Notice.CenterClassificationDate).ThenBy(s => s.Notice.NoticeId).Take(take).ToList();
    }

    // ---------- suggestions for a project ----------

    /// <summary>Keywords taken from a project's name and device description (at most <see cref="MaxKeywords"/>).</summary>
    public static List<string> ProjectKeywords(Project p) => Keywords($"{p.Name} {p.DeviceDescription}").Take(MaxKeywords).ToList();

    /// <summary>
    /// Notices that match the project's keywords. Each keyword scores 3 when found in the trade name or product
    /// code name and 1 when found only in the affected-devices description; Class I adds 2 and Class II adds 1.
    /// </summary>
    public async Task<List<NoticeSuggestion>> SuggestForProjectAsync(Project project, int take = 10, CancellationToken ct = default)
    {
        var keywords = ProjectKeywords(project);
        if (keywords.Count == 0) return [];

        var nameFilters = new List<Expression<Func<Notice, bool>>>();
        var descFilters = new List<Expression<Func<Notice, bool>>>();
        foreach (var k in keywords)
        {
            var p = $"%{Escape(Stem(k))}%";
            nameFilters.Add(n => EF.Functions.Like(n.TradeName!, p, "\\") || EF.Functions.Like(n.ProductCodeName!, p, "\\"));
            descFilters.Add(n => EF.Functions.Like(n.ProductDescription!, p, "\\"));
        }
        // Two bounded queries: name matches (weighted higher) first, then description-only matches.
        var byName = await LightWithDescription(db.Notices.AsNoTracking().Where(AnyOf(nameFilters))
            .OrderBy(n => n.RecallClass == null).ThenBy(n => n.RecallClass).ThenByDescending(n => n.CenterClassificationDate).ThenBy(n => n.NoticeId)
            .Take(MaxCandidates)).ToListAsync(ct);
        var seen = byName.Select(n => n.NoticeId).ToList();
        var byDesc = await LightWithDescription(db.Notices.AsNoTracking().Where(AnyOf(descFilters)).Where(n => !seen.Contains(n.NoticeId))
            .OrderBy(n => n.RecallClass == null).ThenBy(n => n.RecallClass).ThenByDescending(n => n.CenterClassificationDate).ThenBy(n => n.NoticeId)
            .Take(MaxCandidates / 2)).ToListAsync(ct);

        var result = new List<NoticeSuggestion>();
        foreach (var c in byName.Concat(byDesc))
        {
            var names = StemSet(c.TradeName, c.ProductCodeName);
            var desc = StemSet(c.ProductDescription);
            var score = 0;
            var matched = new List<string>();
            foreach (var k in keywords)
            {
                if (Matches(names, k)) { score += 3; matched.Add(k); }
                else if (Matches(desc, k)) { score += 1; matched.Add(k); }
            }
            if (matched.Count == 0) continue;   // LIKE hit inside an unrelated longer word
            score += c.RecallClass switch { "1" => 2, "2" => 1, _ => 0 };
            c.ProductDescription = null;        // not needed by the page; keep the view model small
            result.Add(new NoticeSuggestion(c, score, matched));
        }
        return result.OrderByDescending(s => s.Score).ThenByDescending(s => s.MatchedKeywords.Count).ThenBy(s => ClassRank(s.Notice.RecallClass))
            .ThenByDescending(s => s.Notice.CenterClassificationDate).ThenBy(s => s.Notice.NoticeId).Take(take).ToList();
    }

    // ---------- helpers ----------

    private static IQueryable<Notice> Light(IQueryable<Notice> q) => q.Select(n => new Notice
    {
        NoticeId = n.NoticeId, RecallNumber = n.RecallNumber, ProductCode = n.ProductCode, ProductCodeName = n.ProductCodeName,
        RegulationNumber = n.RegulationNumber, TradeName = n.TradeName, RecallClass = n.RecallClass,
        CenterClassificationDate = n.CenterClassificationDate, FirmName = n.FirmName,
    });

    private static IQueryable<Notice> LightWithDescription(IQueryable<Notice> q) => q.Select(n => new Notice
    {
        NoticeId = n.NoticeId, RecallNumber = n.RecallNumber, ProductCode = n.ProductCode, ProductCodeName = n.ProductCodeName,
        RegulationNumber = n.RegulationNumber, TradeName = n.TradeName, RecallClass = n.RecallClass,
        CenterClassificationDate = n.CenterClassificationDate, FirmName = n.FirmName, ProductDescription = n.ProductDescription,
    });

    private static int ClassRank(string? c) => c is "1" or "2" or "3" ? c[0] - '0' : 4;
    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static bool Same(string? a, string b) => string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);
    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");

    /// <summary>ORs several predicates into one (each with its own captured parameters) so EF sends a single query.</summary>
    private static Expression<Func<Notice, bool>> AnyOf(List<Expression<Func<Notice, bool>>> parts)
    {
        if (parts.Count == 0) return _ => false;
        var param = Expression.Parameter(typeof(Notice), "n");
        Expression body = new Rebind(parts[0].Parameters[0], param).Visit(parts[0].Body);
        foreach (var p in parts.Skip(1)) body = Expression.OrElse(body, new Rebind(p.Parameters[0], param).Visit(p.Body));
        return Expression.Lambda<Func<Notice, bool>>(body, param);
    }

    private sealed class Rebind(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}

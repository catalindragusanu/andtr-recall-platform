using WebApplication1.Models;

namespace WebApplication1.Services;

/// <summary>
/// A small, explainable risk summary of the notices in one review. Pure and deterministic, so it is shown
/// identically on the employee page, the customer page and in the PDF. Contains no internal data.
/// Rules: High if any Class I; Elevated if 3 or more Class II, or Class II make up over half; Low otherwise
/// when notices exist; None when the review is empty.
/// </summary>
public sealed record RiskProfile(
    int ClassI, int ClassII, int ClassIII, int Unclassified,
    DateTime? EarliestClassified, DateTime? LatestClassified,
    int DistinctFirms, string Level, string Explanation)
{
    public const string High = "High";
    public const string Elevated = "Elevated";
    public const string Low = "Low";
    public const string None = "None";

    public int Total => ClassI + ClassII + ClassIII + Unclassified;

    public int GaugePercent => Level switch { High => 100, Elevated => 67, Low => 34, _ => 0 };

    /// <summary>Share of the total (0–100, one decimal) for drawing a stacked bar; 0 when empty.</summary>
    public double Percent(int count) => Total == 0 ? 0 : Math.Round(count * 100.0 / Total, 1);

    public static RiskProfile From(IEnumerable<Notice?> notices)
    {
        var list = notices.Where(n => n is not null).Select(n => n!).ToList();
        int c1 = list.Count(n => n.RecallClass == "1"), c2 = list.Count(n => n.RecallClass == "2"), c3 = list.Count(n => n.RecallClass == "3");
        var other = list.Count - c1 - c2 - c3;
        var dates = list.Where(n => n.CenterClassificationDate is not null).Select(n => n.CenterClassificationDate!.Value).ToList();
        var firms = list.Select(n => n.FirmName?.Trim()).Where(f => !string.IsNullOrEmpty(f))
            .Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var total = list.Count;

        string level, why;
        if (total == 0)
        {
            level = None;
            why = "No notices have been added to this review yet, so there is nothing to assess.";
        }
        else if (c1 > 0)
        {
            level = High;
            why = $"{Count(c1, "Class I recall")} of {Count(total, "notice")} — Class I is the FDA's most serious category, where use of the device could cause serious injury or death.";
        }
        else if (c2 >= 3 || c2 * 2 > total)
        {
            level = Elevated;
            why = $"{c2} of {Count(total, "notice")} {(c2 == 1 ? "is a Class II recall" : "are Class II recalls")}, where use of the device may cause temporary or medically reversible health problems.";
        }
        else
        {
            level = Low;
            why = c2 == 0
                ? $"There are no Class I or Class II recalls among the {Count(total, "notice")}; Class III recalls are unlikely to cause adverse health consequences."
                : $"There are no Class I recalls and only {c2} of {Count(total, "notice")} {(c2 == 1 ? "is" : "are")} Class II; the rest are Class III or unclassified.";
        }

        return new RiskProfile(c1, c2, c3, other,
            dates.Count > 0 ? dates.Min() : null, dates.Count > 0 ? dates.Max() : null,
            firms, level, why);
    }

    private static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";
}

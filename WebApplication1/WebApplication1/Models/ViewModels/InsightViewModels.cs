using WebApplication1.Services;

namespace WebApplication1.Models.ViewModels;

/// <summary>"Similar notices" panel on the notice details page (passed to the _SimilarNotices partial).</summary>
public class SimilarNoticesViewModel
{
    public const string Key = "Insights.SimilarNotices";
    public List<SimilarNotice> Items { get; set; } = [];
    /// <summary>Search-results URL to keep in the links, so "back" still leads to the user's search.</summary>
    public string? Back { get; set; }
}

/// <summary>"Suggested notices" panel on the project details page (passed to the _ProjectSuggestions partial).</summary>
public class ProjectSuggestionsViewModel
{
    public const string Key = "Insights.ProjectSuggestions";
    public int ProjectId { get; set; }
    public List<string> Keywords { get; set; } = [];
    public List<NoticeSuggestion> Items { get; set; } = [];
    /// <summary>The project's reviews the employee can see that are not Done.</summary>
    public List<Review> OpenReviews { get; set; } = [];
    /// <summary>NoticeId → ids of this project's (visible) reviews that already contain it.</summary>
    public Dictionary<int, HashSet<int>> InReviews { get; set; } = [];
    /// <summary>NoticeId → names of this project's reviews that already contain it (for the "already in" mark).</summary>
    public Dictionary<int, List<string>> InReviewNames { get; set; } = [];
}

using System.ComponentModel.DataAnnotations;
using WebApplication1.Services;

namespace WebApplication1.Models.ViewModels;

public class LoginViewModel
{
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(128)] public string Password { get; set; } = "";
    [Display(Name = "Remember me")] public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required, StringLength(120), Display(Name = "Full name")] public string DisplayName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 8)] public string Password { get; set; } = "";
    [DataType(DataType.Password), Compare(nameof(Password)), Display(Name = "Confirm password")] public string ConfirmPassword { get; set; } = "";
}

public class CreateCustomerViewModel
{
    [Required, StringLength(200), Display(Name = "Customer organisation")] public string CustomerName { get; set; } = "";
    [Required, StringLength(120), Display(Name = "Contact name")] public string DisplayName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password), StringLength(128, MinimumLength = 8), Display(Name = "Temporary password")] public string Password { get; set; } = "";
    public List<Customer> ExistingCustomers { get; set; } = [];
}

public class NoticeSearchViewModel
{
    public NoticeSearchQuery Query { get; set; } = new();
    public NoticeSearchResult Result { get; set; } = new();
    /// <summary>Search terms to highlight in the results.</summary>
    public List<string> Terms { get; set; } = [];
    /// <summary>The employee's open reviews, offered as the target for one-click "Add".</summary>
    public List<Review> OpenReviews { get; set; } = [];
    /// <summary>The review results are added to, when the employee has chosen one (and it is theirs and open).</summary>
    public Review? ActiveReview { get; set; }
    /// <summary>Notices already in the active review, shown as "In review" instead of an Add button.</summary>
    public HashSet<int> InActiveReview { get; set; } = [];
}

public class NoticeDetailsViewModel
{
    public Notice Notice { get; set; } = null!;
    public List<Review> Reviews { get; set; } = [];
    public List<int> InReviewIds { get; set; } = [];
    public string? Back { get; set; }
}

public class ProjectsViewModel
{
    public List<Project> Projects { get; set; } = [];
    public List<Customer> Customers { get; set; } = [];
    public string? Q { get; set; }
    public string? Status { get; set; }
    public ProjectStats Stats { get; set; } = new(0, 0, 0, 0);
    public Dictionary<int, ProjectReviewCounts> ReviewCounts { get; init; } = [];
    /// <summary>Risk profile of each project's notices (all visible reviews, before filters).</summary>
    public Dictionary<int, RiskProfile> Risk { get; init; } = [];
    /// <summary>Notices per classification year in the whole dataset.</summary>
    public List<YearCount> Trend { get; init; } = [];
}

public record ProjectReviewCounts(int Total, int InProgress, int Done, int Shared);

/// <summary>Figures shown on the employee dashboard (Projects page).</summary>
public record ProjectStats(int Projects, int OpenReviews, int DoneReviews, int SharedReviews);

public class ConfirmRemoveViewModel
{
    public ReviewNotice Link { get; set; } = null!;
    public int CommentCount { get; set; }
}

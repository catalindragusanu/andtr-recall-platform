using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace WebApplication1.Models;

public static class Roles
{
    public const string Employee = "Employee";
    public const string Customer = "Customer";
}

public static class ReviewStatus
{
    public const string InProgress = "In progress";
    public const string Done = "Done";
}

public class ApplicationUser : IdentityUser
{
    [MaxLength(120)] public string DisplayName { get; set; } = "";
    /// <summary>Set for customer users only; links the user to a customer organisation.</summary>
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    /// <summary>Employee registrations stay pending until an approved employee approves them (US-03).</summary>
    public bool EmployeeRequested { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Customer
{
    public int CustomerId { get; set; }
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Project> Projects { get; set; } = [];
    public List<ApplicationUser> Users { get; set; } = [];
}

public class Project
{
    public int ProjectId { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(2000)] public string? DeviceDescription { get; set; }
    public string CreatedByUserId { get; set; } = "";
    public ApplicationUser? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Review> Reviews { get; set; } = [];
}

public class Review
{
    public int ReviewId { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = ReviewStatus.InProgress;
    public string OwnerId { get; set; } = "";
    public ApplicationUser? Owner { get; set; }
    /// <summary>Customer-visible findings summary (appears on the shared page and in the PDF).</summary>
    [MaxLength(4000)] public string? Summary { get; set; }
    /// <summary>Employee-only. Never rendered on customer pages or in the PDF.</summary>
    [MaxLength(4000)] public string? InternalNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public List<ReviewNotice> ReviewNotices { get; set; } = [];
    public List<ReviewShare> Shares { get; set; } = [];
    public List<Comment> Comments { get; set; } = [];
}

/// <summary>Imported FDA record. Read-only to users; identified by SourceKey (RecallNumber|ProductCode).</summary>
public class Notice
{
    public int NoticeId { get; set; }
    [Required, MaxLength(80)] public string SourceKey { get; set; } = "";
    [Required, MaxLength(30)] public string RecallNumber { get; set; } = "";
    [MaxLength(20)] public string? ProductCode { get; set; }
    [MaxLength(200)] public string? ProductCodeName { get; set; }
    [MaxLength(30)] public string? RegulationNumber { get; set; }
    [MaxLength(400)] public string? WebAddress { get; set; }
    public string? ProductDescription { get; set; }
    [MaxLength(300)] public string? TradeName { get; set; }
    [MaxLength(10)] public string? RecallClass { get; set; }
    public DateTime? CenterClassificationDate { get; set; }
    public DateTime? PostedInternetDate { get; set; }
    public DateTime? TerminationDate { get; set; }
    [MaxLength(30)] public string? FeiNumber { get; set; }
    [MaxLength(300)] public string? FirmName { get; set; }
    public string? ManufacturerRecallReason { get; set; }
    [MaxLength(100)] public string? ImportSource { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;

    public string ClassLabel => RecallClass switch
    {
        "1" => "Class I", "2" => "Class II", "3" => "Class III",
        null or "" => "Unclassified", var c => "Class " + c
    };
}

public class ReviewNotice
{
    public int ReviewId { get; set; }
    public Review? Review { get; set; }
    public int NoticeId { get; set; }
    public Notice? Notice { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    public string AddedByUserId { get; set; } = "";
}

public class Comment
{
    public int CommentId { get; set; }
    public int ReviewId { get; set; }
    public Review? Review { get; set; }
    /// <summary>Null = review-level comment; otherwise the notice must belong to the review (checked in the service).</summary>
    public int? NoticeId { get; set; }
    public Notice? Notice { get; set; }
    public string AuthorId { get; set; } = "";
    public ApplicationUser? Author { get; set; }
    [Required, MaxLength(2000)] public string Body { get; set; } = "";
    /// <summary>Employee comments default to internal; customers only ever see non-internal ones.</summary>
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EditedAt { get; set; }
}

public class ReviewShare
{
    public int ReviewShareId { get; set; }
    public int ReviewId { get; set; }
    public Review? Review { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string GrantedByUserId { get; set; } = "";
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }
    public string? RevokedByUserId { get; set; }
    public bool IsActive => RevokedAt == null;
}

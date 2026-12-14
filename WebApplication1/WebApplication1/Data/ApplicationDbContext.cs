using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<ReviewNotice> ReviewNotices => Set<ReviewNotice>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<ReviewShare> ReviewShares => Set<ReviewShare>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<ApplicationUser>()
            .HasOne(u => u.Customer).WithMany(c => c.Users)
            .HasForeignKey(u => u.CustomerId).OnDelete(DeleteBehavior.Restrict);

        b.Entity<Customer>().HasIndex(c => c.Name).IsUnique();

        b.Entity<Project>(e =>
        {
            e.HasOne(p => p.Customer).WithMany(c => c.Projects).HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.CreatedBy).WithMany().HasForeignKey(p => p.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p => new { p.CustomerId, p.Name }).IsUnique();
        });

        b.Entity<Review>(e =>
        {
            e.HasOne(r => r.Project).WithMany(p => p.Reviews).HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(r => new { r.ProjectId, r.Name }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Review_Status", "[Status] IN (N'In progress', N'Done')"));
        });

        // Notices are source data: unique SourceKey; RecallNumber is NOT unique (one recall, several product codes).
        b.Entity<Notice>(e =>
        {
            e.HasIndex(n => n.SourceKey).IsUnique();
            e.HasIndex(n => n.RecallNumber);
            e.HasIndex(n => n.CenterClassificationDate);
            e.HasIndex(n => n.FirmName);
            e.Property(n => n.CenterClassificationDate).HasColumnType("date");
            e.Property(n => n.PostedInternetDate).HasColumnType("date");
            e.Property(n => n.TerminationDate).HasColumnType("date");
            e.Ignore(n => n.ClassLabel);
        });

        b.Entity<ReviewNotice>(e =>
        {
            e.HasKey(rn => new { rn.ReviewId, rn.NoticeId }); // enforces unique review-notice pairs
            e.HasOne(rn => rn.Review).WithMany(r => r.ReviewNotices).HasForeignKey(rn => rn.ReviewId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(rn => rn.Notice).WithMany().HasForeignKey(rn => rn.NoticeId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Comment>(e =>
        {
            e.HasOne(c => c.Review).WithMany(r => r.Comments).HasForeignKey(c => c.ReviewId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Notice).WithMany().HasForeignKey(c => c.NoticeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Author).WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => new { c.ReviewId, c.NoticeId });
        });

        b.Entity<ReviewShare>(e =>
        {
            e.HasOne(s => s.Review).WithMany(r => r.Shares).HasForeignKey(s => s.ReviewId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
            // At most one ACTIVE grant per review+customer; revoked rows are kept as audit history.
            e.HasIndex(s => new { s.ReviewId, s.CustomerId }).IsUnique().HasFilter("[RevokedAt] IS NULL");
            e.Ignore(s => s.IsActive);
        });
    }
}

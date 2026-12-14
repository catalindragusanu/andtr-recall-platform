using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Services;

/// <summary>Counts employee registrations waiting for approval, for the badge on the Approvals menu link.</summary>
public class PendingApprovals(ApplicationDbContext db)
{
    public IQueryable<ApplicationUser> Registrations() => db.Users
        .Where(u => u.EmployeeRequested && u.CustomerId == null
            && !db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Employee)));

    public Task<int> CountAsync() => Registrations().CountAsync();
}

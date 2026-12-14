using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Services;

public interface ICurrentActor
{
    Task<Actor?> GetAsync();
}

/// <summary>Resolves the acting user from the cookie principal; CustomerId is always read fresh from the database.</summary>
public class CurrentActor(IHttpContextAccessor http, ApplicationDbContext db) : ICurrentActor
{
    private Actor? _cached;
    private bool _loaded;

    public async Task<Actor?> GetAsync()
    {
        if (_loaded) return _cached;
        _loaded = true;
        var principal = http.HttpContext?.User;
        var id = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (principal?.Identity?.IsAuthenticated != true || id is null) return null;
        var isEmployee = principal.IsInRole(Roles.Employee);
        var isCustomer = principal.IsInRole(Roles.Customer);
        int? customerId = null;
        if (isCustomer && !isEmployee)
            customerId = await db.Users.Where(u => u.Id == id).Select(u => u.CustomerId).FirstOrDefaultAsync();
        if (!isEmployee && customerId is null) return null; // pending / role-less accounts get no access
        return _cached = new Actor(id, isEmployee, customerId);
    }
}

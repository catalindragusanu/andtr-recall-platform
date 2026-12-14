using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Models.ViewModels;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Employee-only account administration: approving employee registrations (US-03)
/// and creating customer accounts (US-04).
/// </summary>
[Authorize(Roles = Roles.Employee)]
public class StaffController(
    ICurrentActor actors, UserManager<ApplicationUser> users, ApplicationDbContext db, PendingApprovals pending) : AppController(actors)
{
    // ---------- employee approvals ----------

    /// <summary>Lists self-registered accounts that do not have the Employee role yet.</summary>
    public async Task<IActionResult> Approvals()
    {
        return View(await pending.Registrations().AsNoTracking().OrderBy(u => u.CreatedAt).ToListAsync());
    }

    /// <summary>Grants the Employee role and refreshes the security stamp so the new role applies on next sign-in.</summary>
    [HttpPost]
    public async Task<IActionResult> Approve(string id)
    {
        var u = string.IsNullOrEmpty(id) ? null : await users.FindByIdAsync(id);
        if (u is null || !u.EmployeeRequested || u.CustomerId is not null) return NotFound();
        var added = await users.AddToRoleAsync(u, Roles.Employee);
        if (!added.Succeeded) { TempData["Error"] = "Could not approve: " + string.Join("; ", added.Errors.Select(e => e.Description)); return RedirectToAction(nameof(Approvals)); }
        await users.UpdateSecurityStampAsync(u);
        TempData["Success"] = $"{u.DisplayName} is now an authorised employee.";
        return RedirectToAction(nameof(Approvals));
    }

    /// <summary>Deletes a pending registration. Approved employees cannot be removed here.</summary>
    [HttpPost]
    public async Task<IActionResult> Reject(string id)
    {
        var u = string.IsNullOrEmpty(id) ? null : await users.FindByIdAsync(id);
        if (u is null || !u.EmployeeRequested || u.CustomerId is not null || await users.IsInRoleAsync(u, Roles.Employee)) return NotFound();
        var deleted = await users.DeleteAsync(u);
        if (!deleted.Succeeded) { TempData["Error"] = "Could not remove the registration: " + string.Join("; ", deleted.Errors.Select(e => e.Description)); return RedirectToAction(nameof(Approvals)); }
        TempData["Success"] = "Registration rejected and removed.";
        return RedirectToAction(nameof(Approvals));
    }

    // ---------- customer accounts ----------

    [HttpGet]
    public async Task<IActionResult> CreateCustomer() => View(new CreateCustomerViewModel { ExistingCustomers = await db.Customers.OrderBy(c => c.Name).ToListAsync() });

    /// <summary>
    /// Creates (or reuses) the customer organisation, then the account and its Customer role.
    /// Any failure undoes the steps already taken so no half-created account is left behind.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateCustomer(CreateCustomerViewModel m)
    {
        m.ExistingCustomers = await db.Customers.OrderBy(c => c.Name).ToListAsync();
        if (!ModelState.IsValid) return View(m);
        var org = await db.Customers.FirstOrDefaultAsync(c => c.Name == m.CustomerName.Trim());
        var createdOrg = false;
        if (org is null)
        {
            createdOrg = true;
            org = new Customer { Name = m.CustomerName.Trim() };
            db.Customers.Add(org);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException)
            {   // a concurrent request created the same organisation first: use theirs
                db.Entry(org).State = EntityState.Detached;
                createdOrg = false;
                org = await db.Customers.FirstOrDefaultAsync(c => c.Name == m.CustomerName.Trim());
                if (org is null)
                {
                    ModelState.AddModelError("", "The organisation could not be saved. Please try again.");
                    return View(m);
                }
            }
        }
        var user = new ApplicationUser { UserName = m.Email.Trim(), Email = m.Email.Trim(), DisplayName = m.DisplayName.Trim(), CustomerId = org.CustomerId };
        var result = await users.CreateAsync(user, m.Password);
        if (!result.Succeeded)
        {
            await RemoveEmptyOrganisationAsync(org, createdOrg);
            AddIdentityErrors(result);
            m.ExistingCustomers = await db.Customers.OrderBy(c => c.Name).ToListAsync();
            return View(m);
        }
        var role = await users.AddToRoleAsync(user, Roles.Customer);
        if (!role.Succeeded)
        {
            await users.DeleteAsync(user);   // never leave a role-less customer account behind
            await RemoveEmptyOrganisationAsync(org, createdOrg);
            AddIdentityErrors(role);
            m.ExistingCustomers = await db.Customers.OrderBy(c => c.Name).ToListAsync();
            return View(m);
        }
        TempData["Success"] = $"Customer account created for {user.DisplayName} ({org.Name}). Share the password with them securely.";
        return RedirectToAction(nameof(CreateCustomer));
    }

    /// <summary>Deletes an organisation created by this request when its first account could not be created.</summary>
    private async Task RemoveEmptyOrganisationAsync(Customer org, bool createdByThisRequest)
    {
        if (!createdByThisRequest) return;
        var inUse = await db.Users.AnyAsync(u => u.CustomerId == org.CustomerId) || await db.Projects.AnyAsync(p => p.CustomerId == org.CustomerId);
        if (inUse) return;
        db.Customers.Remove(org);
        try { await db.SaveChangesAsync(); } catch (DbUpdateException) { db.ChangeTracker.Clear(); }
    }
}

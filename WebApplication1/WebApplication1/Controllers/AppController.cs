using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Base class for every controller in the application. Resolves the signed-in actor
/// (employee or customer) and provides small helpers shared by the controllers.
/// </summary>
public abstract class AppController(ICurrentActor actors) : Controller
{
    /// <summary>The signed-in actor, or null for anonymous or role-less (pending) users.</summary>
    protected async Task<Actor?> ActorAsync() => await actors.GetAsync();

    /// <summary>For actions already restricted by [Authorize]: the actor always exists there.</summary>
    protected async Task<Actor> ActorRequiredAsync() => (await ActorAsync())!;

    /// <summary>Copies ASP.NET Core Identity errors into the model state so the form can display them.</summary>
    protected void AddIdentityErrors(IdentityResult result)
    {
        foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
    }

    /// <summary>True when a supplied value could not be bound (for example done=garbage). Such posts change nothing.</summary>
    protected bool Malformed => !ModelState.IsValid;
}

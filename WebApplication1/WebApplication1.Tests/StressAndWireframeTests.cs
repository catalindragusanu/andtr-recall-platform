using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

public class StressAndWireframeTests(AppFactory f) : IClassFixture<AppFactory>
{
    private async Task<T> Svc<T>(Func<WorkspaceService, Task<T>> fn)
    {
        using var s = f.Services.CreateScope();
        return await fn(s.ServiceProvider.GetRequiredService<WorkspaceService>());
    }

    private async Task<Actor> Act(string email) => await f.WithDb(async db =>
    {
        var u = await db.Users.FirstAsync(x => x.Email == email);
        var emp = await db.UserRoles.AnyAsync(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Employee));
        return new Actor(u.Id, emp, u.CustomerId);
    });

    // WF-04: "Completed reviews must be reopened first."
    [Fact]
    public async Task Notices_cannot_be_added_to_a_Done_review_until_reopened()
    {
        var emp = await Act("employee1@andtr.test");
        var pid = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var (_, r) = await Svc(s => s.CreateReviewAsync(emp, pid, "DoneBlock" + Guid.NewGuid().ToString("N")[..5]));
        var nid = await f.WithDb(db => db.Notices.Select(n => n.NoticeId).FirstAsync());
        await Svc(s => s.SetStatusAsync(emp, r!.ReviewId, true));
        Assert.Equal(Outcome.Conflict, (await Svc(s => s.AddNoticeAsync(emp, r!.ReviewId, nid))).Outcome);
        await Svc(s => s.SetStatusAsync(emp, r!.ReviewId, false));
        Assert.True((await Svc(s => s.AddNoticeAsync(emp, r!.ReviewId, nid)).ContinueWith(t => t.Result.Ok)));
    }

    // Deadlock check: heavy mixed concurrent load on serializable paths; no request may throw.
    [Fact]
    public async Task Heavy_concurrent_comment_share_revoke_remove_load_throws_nothing()
    {
        var emp = await Act("employee1@andtr.test");
        var alice = await Act("alice@acme.test");
        var pid = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var nids = await f.WithDb(db => db.Notices.OrderBy(n => n.NoticeId).Select(n => n.NoticeId).Take(3).ToListAsync());
        var errors = new List<string>();
        var rnd = new Random(7);
        for (var round = 0; round < 6; round++)
        {
            var (_, r) = await Svc(s => s.CreateReviewAsync(emp, pid, "Stress" + Guid.NewGuid().ToString("N")[..6]));
            foreach (var n in nids) await Svc(s => s.AddNoticeAsync(emp, r!.ReviewId, n));
            await Svc(s => s.ShareAsync(emp, r!.ReviewId));
            var id = r!.ReviewId;
            var tasks = new List<Task>();
            for (var i = 0; i < 40; i++)
            {
                var pick = rnd.Next(5); var nid = nids[rnd.Next(nids.Count)]; var k = i;
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        switch (pick)
                        {
                            case 0: await Svc(s => s.AddCustomerCommentAsync(alice, id, nid, "c" + k)); break;
                            case 1: await Svc(s => s.AddEmployeeCommentAsync(emp, id, nid, "e" + k, true)); break;
                            case 2: await Svc(s => s.RemoveNoticeAsync(emp, id, nid)); break;
                            case 3: await Svc(s => s.RevokeAsync(emp, id)); break;
                            default: await Svc(s => s.ShareAsync(emp, id)); break;
                        }
                    }
                    catch (Exception ex) { lock (errors) errors.Add(pick + ": " + ex.GetType().Name + " " + ex.Message[..Math.Min(120, ex.Message.Length)]); }
                }));
            }
            await Task.WhenAll(tasks);
        }
        Assert.True(errors.Count == 0, string.Join("\n", errors.Take(8)) + $"\n({errors.Count} errors)");
    }
}

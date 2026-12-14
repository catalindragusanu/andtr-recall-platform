using WebApplication1.Models;

namespace WebApplication1.Services;

/// <summary>
/// The demo project that carries the live watch heart-rate panel (HUAWEI WATCH GT 5 over Web Bluetooth).
/// Readings never leave the browser tab; the panel is shown only to the project's creator.
/// </summary>
public static class LiveHeartMonitor
{
    public const string ProjectName = "HeartSense HS-5";
    public const string CustomerName = "Acme Cardio Ltd (demo)";
    public const string Description =
        "Wearable heart-rate monitor: live readings from a HUAWEI WATCH GT 5 over Bluetooth, with a beating heart and illustrative pulse trace (demo project).";

    /// <summary>True when <paramref name="p"/> is the heart-monitor project and <paramref name="a"/> created it.</summary>
    public static bool ShowsFor(Project p, Actor a) =>
        p.CreatedByUserId == a.UserId && p.Name == ProjectName && p.Customer?.Name == CustomerName;
}

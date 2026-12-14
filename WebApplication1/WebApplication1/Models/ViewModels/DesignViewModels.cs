namespace WebApplication1.Models.ViewModels;

/// <summary>Live figures about the imported FDA dataset for the public landing page (no customer or review data).</summary>
public record LandingViewModel(int Notices, int ClassI, int ClassII, int ClassIII, int Firms, int? FirstYear, int? LastYear);

/// <summary>Recall notices per classification year, for the dashboard sparkline.</summary>
public record YearCount(int Year, int Count);

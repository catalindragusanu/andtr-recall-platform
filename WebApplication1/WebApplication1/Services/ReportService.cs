using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WebApplication1.Models;

namespace WebApplication1.Services;

/// <summary>
/// Builds the findings PDF from a review that has ALREADY been filtered for customer visibility
/// (no internal notes, no internal comments). The same document is used for employee download (US-25)
/// and customer download (US-24), so what staff preview is exactly what customers get.
/// </summary>
public class ReportService
{
    static ReportService() => QuestPDF.Settings.License = LicenseType.Community;

    private static string D(DateTime? d) => d?.ToString("dd MMM yyyy") ?? "not recorded";

    // Palette shared with the web app's design system.
    private const string Ink = "#060A13", Panel = "#0F1728", PanelLine = "#1E2A44", Accent = "#0E7490", AccentBright = "#22D3EE",
        Violet = "#6D28D9", Body = "#0F172A", Muted = "#475569", Hairline = "#E2E8F0", Soft = "#F4F7FB";

    private static string ClassColor(string? recallClass) => recallClass switch
    {
        "1" => "#E11D48", "2" => "#F59E0B", "3" => "#14B8A6", _ => "#94A3B8",
    };

    private static string LevelColor(string level) => level switch
    {
        RiskProfile.High => "#E11D48", RiskProfile.Elevated => "#F59E0B", RiskProfile.Low => "#14B8A6", _ => "#94A3B8",
    };

    public byte[] BuildPdf(Review review)
    {
        var notices = review.ReviewNotices.OrderBy(rn => rn.Notice!.CenterClassificationDate).ThenBy(rn => rn.NoticeId).ToList();
        var shared = review.Comments.Where(c => !c.IsInternal).ToList();
        var risk = RiskProfile.From(notices.Select(rn => rn.Notice));
        var generated = DateTime.UtcNow;

        return Document.Create(doc =>
        {
            // ---------- Cover: dark page with the risk gauge and key figures ----------
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.PageColor(Ink);
                page.Margin(48);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor("#E7EDF7"));
                page.Background().Svg(CoverBackgroundSvg());

                page.Content().Column(col =>
                {
                    col.Spacing(10);
                    col.Item().Text("ANDTR  ·  MEDICAL DEVICE SAFETY REVIEW").FontSize(8).LetterSpacing(0.2f).FontColor(AccentBright);
                    col.Item().PaddingTop(70).Text(review.Name).FontSize(30).Bold().FontColor("#FFFFFF");
                    col.Item().Text($"{review.Project!.Name}  ·  {review.Project.Customer!.Name}").FontSize(12).FontColor("#9AA9C0");

                    col.Item().PaddingTop(40).Row(row =>
                    {
                        row.ConstantItem(190).Column(g =>
                        {
                            g.Item().Width(190).Svg(GaugeSvg(risk));
                            g.Item().AlignCenter().Text(risk.Level.ToUpperInvariant()).FontSize(20).Bold().FontColor(LevelColor(risk.Level));
                            g.Item().AlignCenter().Text("RISK LEVEL").FontSize(7).LetterSpacing(0.2f).FontColor("#8392AA");
                        });
                        row.RelativeItem().PaddingLeft(24).AlignMiddle().Text(risk.Explanation).FontSize(11).LineHeight(1.4f).FontColor("#C9D4E5");
                    });

                    col.Item().PaddingTop(36).Row(row =>
                    {
                        row.Spacing(10);
                        Metric(row, risk.Total.ToString(), "notices", AccentBright);
                        Metric(row, risk.ClassI.ToString(), "Class I", ClassColor("1"));
                        Metric(row, risk.ClassII.ToString(), "Class II", ClassColor("2"));
                        Metric(row, risk.ClassIII.ToString(), "Class III", ClassColor("3"));
                        Metric(row, risk.DistinctFirms.ToString(), "firms", "#C9D4E5");
                    });
                });

                page.Footer().Column(f =>
                {
                    f.Item().PaddingBottom(8).LineHorizontal(0.6f).LineColor(PanelLine);
                    f.Item().Row(r =>
                    {
                        r.RelativeItem().Text($"Status: {review.Status}" + (review.CompletedAt is { } done ? $"  ·  completed {done:dd MMM yyyy}" : "")).FontSize(8).FontColor("#8392AA");
                        r.RelativeItem().AlignRight().Text($"Generated {generated:dd MMM yyyy HH:mm} UTC").FontSize(8).FontColor("#8392AA");
                    });
                    f.Item().PaddingTop(4).Text("Customer copy. Internal notes and internal comments are never included.").FontSize(7).FontColor("#64748B");
                });
            });

            // ---------- Body: printer-friendly pages ----------
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor(Body));

                page.Header().Column(h =>
                {
                    h.Item().Row(r =>
                    {
                        r.RelativeItem().Text(review.Name).FontSize(9).SemiBold().FontColor(Body);
                        r.RelativeItem().AlignRight().Text($"{review.Project!.Name}  ·  {review.Project.Customer!.Name}").FontSize(8).FontColor(Muted);
                    });
                    h.Item().PaddingTop(5).Height(2).Row(r => { r.RelativeItem().Background(Accent); r.RelativeItem().Background(Violet); });
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(10);
                    SectionTitle(col, "Findings summary");
                    col.Item().Background(Soft).BorderLeft(3).BorderColor(Accent).Padding(10)
                        .Text(string.IsNullOrWhiteSpace(review.Summary) ? "No summary has been recorded for this review." : review.Summary).LineHeight(1.35f);
                    col.Item().Text($"{notices.Count} source notice(s): " + string.Join(", ",
                        notices.GroupBy(n => n.Notice!.ClassLabel).OrderBy(g => g.Key).Select(g => $"{g.Count()} × {g.Key}"))).FontSize(9).FontColor(Muted);

                    RiskSection(col, risk);

                    SectionTitle(col, "Supporting notices");
                    if (notices.Count == 0) col.Item().Text("No notices have been added to this review yet.").FontColor(Muted);
                    foreach (var rn in notices)
                    {
                        var n = rn.Notice!;
                        col.Item().Border(0.6f).BorderColor(Hairline).Row(row =>
                        {
                            row.ConstantItem(4).Background(ClassColor(n.RecallClass));
                            row.RelativeItem().Padding(10).Column(c =>
                            {
                                c.Spacing(3);
                                c.Item().Row(t =>
                                {
                                    t.RelativeItem().Text(text =>
                                    {
                                        text.Span(n.RecallNumber).Bold().FontSize(11);
                                        text.Span($"   {n.TradeName ?? n.ProductCodeName ?? "not recorded"}").FontSize(10).SemiBold();
                                    });
                                    t.AutoItem().Background(ClassColor(n.RecallClass)).PaddingHorizontal(6).PaddingVertical(1)
                                        .Text(n.ClassLabel).FontSize(8).Bold().FontColor("#FFFFFF");
                                });
                                c.Item().Text($"{n.FirmName ?? "Company not recorded"}  ·  classified {D(n.CenterClassificationDate)}").FontSize(9).FontColor(Muted);
                                c.Item().PaddingTop(2).Text(t => { t.Span("Reason for recall  ").FontSize(8).SemiBold().FontColor(Accent); t.Span(n.ManufacturerRecallReason ?? "not recorded"); });
                                c.Item().Text(t => { t.Span("Affected devices  ").FontSize(8).SemiBold().FontColor(Accent); t.Span(n.ProductDescription ?? "not recorded").FontSize(9); });
                                c.Item().Text($"Posted: {D(n.PostedInternetDate)}   Terminated: {D(n.TerminationDate)}").FontSize(8).FontColor(Muted);
                                if (!string.IsNullOrWhiteSpace(n.WebAddress)) c.Item().Hyperlink(n.WebAddress).Text($"Source: {n.WebAddress}").FontSize(8).FontColor(Accent);
                                var mine = shared.Where(x => x.NoticeId == n.NoticeId).ToList();
                                if (mine.Count > 0)
                                {
                                    c.Item().PaddingTop(4).Text("Comments").FontSize(9).Bold();
                                    foreach (var x in mine)
                                        c.Item().Background(Soft).Padding(6).Text(t =>
                                        {
                                            t.Span($"{x.Author?.DisplayName ?? "User"} · {x.CreatedAt:dd MMM yyyy}\n").FontSize(8).FontColor(Muted);
                                            t.Span(x.Body).FontSize(9);
                                        });
                                }
                            });
                        });
                    }
                    var reviewLevel = shared.Where(c => c.NoticeId is null).ToList();
                    if (reviewLevel.Count > 0)
                    {
                        SectionTitle(col, "Review discussion");
                        foreach (var c in reviewLevel)
                            col.Item().Background(Soft).BorderLeft(3).BorderColor(Violet).Padding(8).Text(t =>
                            {
                                t.Span($"{c.Author?.DisplayName ?? "User"} · {c.CreatedAt:dd MMM yyyy}\n").FontSize(8).FontColor(Muted);
                                t.Span(c.Body);
                            });
                    }
                });

                page.Footer().Row(r =>
                {
                    r.RelativeItem().Text("ANDtr review report").FontSize(8).FontColor(Muted);
                    r.RelativeItem().AlignRight().Text(t =>
                    {
                        t.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
                        t.Span("Page "); t.CurrentPageNumber(); t.Span(" of "); t.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static void SectionTitle(ColumnDescriptor col, string title) =>
        col.Item().PaddingTop(8).Row(r =>
        {
            r.ConstantItem(3).Background(Accent);
            r.RelativeItem().PaddingLeft(8).Text(title).FontSize(14).Bold().FontColor(Body);
        });

    private static void Metric(RowDescriptor row, string value, string label, string color) =>
        row.RelativeItem().Background(Panel).Border(0.6f).BorderColor(PanelLine).Padding(10).Column(c =>
        {
            c.Item().Text(value).FontSize(22).Bold().FontColor(color);
            c.Item().Text(label).FontSize(8).FontColor("#9AA9C0");
        });

    /// <summary>Semicircle gauge: grey track plus a coloured arc for the risk level (None 0%, Low 34%, Elevated 67%, High 100%).</summary>
    private static string GaugeSvg(RiskProfile risk)
    {
        static string F(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        var pct = risk.GaugePercent / 100.0;
        const double cx = 60, cy = 62, r = 48;
        var a = Math.PI * (1 - pct);
        var value = pct <= 0 ? "" :
            $"<path d=\"M12 62 A48 48 0 0 1 {F(cx + r * Math.Cos(a))} {F(cy - r * Math.Sin(a))}\" fill=\"none\" stroke=\"{LevelColor(risk.Level)}\" stroke-width=\"10\" stroke-linecap=\"round\"/>";
        return "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 120 70\">" +
               "<path d=\"M12 62 A48 48 0 0 1 108 62\" fill=\"none\" stroke=\"#1E2A44\" stroke-width=\"10\" stroke-linecap=\"round\"/>" +
               value + "</svg>";
    }

    /// <summary>Decorative cover background: radar rings in the top-right corner and a fine grid fading downwards.</summary>
    private static string CoverBackgroundSvg()
    {
        var sb = new System.Text.StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 595 842\">");
        sb.Append("<defs><linearGradient id=\"fade\" gradientUnits=\"userSpaceOnUse\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"520\"><stop offset=\"0\" stop-color=\"#22D3EE\" stop-opacity=\"0.07\"/><stop offset=\"1\" stop-color=\"#22D3EE\" stop-opacity=\"0\"/></linearGradient>");
        sb.Append("<radialGradient id=\"glow\" cx=\"0.85\" cy=\"0.12\" r=\"0.55\"><stop offset=\"0\" stop-color=\"#6D28D9\" stop-opacity=\"0.35\"/><stop offset=\"1\" stop-color=\"#6D28D9\" stop-opacity=\"0\"/></radialGradient></defs>");
        sb.Append("<rect width=\"595\" height=\"842\" fill=\"url(#glow)\"/>");
        for (var x = 0; x <= 595; x += 33) sb.Append($"<line x1=\"{x}\" y1=\"0\" x2=\"{x}\" y2=\"520\" stroke=\"url(#fade)\" stroke-width=\"0.6\"/>");
        for (var y = 0; y <= 500; y += 33) sb.Append($"<line x1=\"0\" y1=\"{y}\" x2=\"595\" y2=\"{y}\" stroke=\"#22D3EE\" stroke-opacity=\"{(0.06 * (1 - y / 500.0)).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}\" stroke-width=\"0.6\"/>");
        foreach (var r in new[] { 60, 110, 160, 210 }) sb.Append($"<circle cx=\"520\" cy=\"110\" r=\"{r}\" fill=\"none\" stroke=\"#22D3EE\" stroke-opacity=\"0.14\" stroke-width=\"0.8\"/>");
        sb.Append("<circle cx=\"470\" cy=\"60\" r=\"3\" fill=\"#E11D48\"/><circle cx=\"580\" cy=\"190\" r=\"2.5\" fill=\"#F59E0B\"/><circle cx=\"430\" cy=\"170\" r=\"2.5\" fill=\"#14B8A6\"/>");
        sb.Append("<rect x=\"0\" y=\"836\" width=\"298\" height=\"6\" fill=\"#0E7490\"/><rect x=\"298\" y=\"836\" width=\"297\" height=\"6\" fill=\"#6D28D9\"/>");
        return sb.Append("</svg>").ToString();
    }

    /// <summary>Risk profile: level, one-sentence explanation, a stacked class bar and the key figures.</summary>
    private static void RiskSection(ColumnDescriptor col, RiskProfile risk)
    {
        var levelColor = LevelColor(risk.Level);
        col.Item().PaddingTop(8).Row(r =>
        {
            r.ConstantItem(3).Background(Accent);
            r.RelativeItem().PaddingLeft(8).Text(t =>
            {
                t.Span("Risk profile: ").FontSize(14).Bold();
                t.Span(risk.Level).FontSize(14).Bold().FontColor(levelColor);
            });
        });
        col.Item().Text(risk.Explanation);
        if (risk.Total == 0) return;

        var segments = new (int Count, string Color)[]
        {
            (risk.ClassI, ClassColor("1")), (risk.ClassII, ClassColor("2")), (risk.ClassIII, ClassColor("3")), (risk.Unclassified, ClassColor(null)),
        };
        col.Item().Height(10).Row(row =>
        {
            foreach (var (count, color) in segments.Where(s => s.Count > 0)) row.RelativeItem(count).Background(color);
        });
        col.Item().Text($"Class I: {risk.ClassI}   Class II: {risk.ClassII}   Class III: {risk.ClassIII}   Unclassified: {risk.Unclassified}   |   " +
                        $"Firms: {risk.DistinctFirms}   |   Classified: {D(risk.EarliestClassified)} – {D(risk.LatestClassified)}").FontSize(9);
    }
}

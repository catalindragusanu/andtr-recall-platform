using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Tests;

/// <summary>Checks the imported catalogue against the team's original Excel workbook (no Excel library needed).</summary>
public class OriginalWorkbookTests(AppFactory f) : IClassFixture<AppFactory>
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    private static string? Norm(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : Regex.Replace(s.Replace("_x000D_", ""), @"\s+", " ").Trim();

    private static List<string?[]> ReadSheet(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var shared = XDocument.Load(zip.GetEntry("xl/sharedStrings.xml")!.Open()).Root!.Elements(Ns + "si")
            .Select(si => string.Concat(si.Descendants(Ns + "t").Select(t => t.Value))).ToList();
        var sheet = XDocument.Load(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var result = new List<string?[]>();
        foreach (var row in sheet.Descendants(Ns + "row"))
        {
            var cells = new string?[13];
            foreach (var c in row.Elements(Ns + "c"))
            {
                var col = Regex.Match((string)c.Attribute("r")!, "^[A-Z]+").Value[0] - 'A';
                if (col >= 13) continue;
                var v = c.Element(Ns + "v")?.Value;
                cells[col] = (string?)c.Attribute("t") switch
                {
                    "s" when v is not null => shared[int.Parse(v)],
                    "inlineStr" => string.Concat(c.Descendants(Ns + "t").Select(t => t.Value)),
                    _ => v,
                };
            }
            result.Add(cells);
        }
        return result;
    }

    [Fact]
    public async Task Imported_catalogue_matches_the_original_workbook_row_for_row()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WebApplication1", "Data", "SeedData", "source", "FDAdataset.xlsx");
        Assert.True(File.Exists(path), "original workbook missing: " + path);
        var rows = ReadSheet(path).Skip(1).Where(r => r[3] is not null).ToList();   // skip header; blank spacer rows have no recall number
        Assert.Equal(616, rows.Count);

        var db = await f.WithDb(d => d.Notices.AsNoTracking().ToListAsync());
        Assert.Equal(rows.Count, db.Count);
        var byKey = db.ToDictionary(n => n.SourceKey, StringComparer.OrdinalIgnoreCase);

        var problems = new List<string>();
        foreach (var r in rows)
        {
            var key = $"{r[3]!.Trim()}|{r[0]!.Trim()}";
            if (!byKey.TryGetValue(key, out var n)) { problems.Add("missing " + key); continue; }
            void Check(string field, string? sheet, string? stored) { if (Norm(sheet) != Norm(stored)) problems.Add($"{key} {field}"); }
            Check("productCodeName", r[1], n.ProductCodeName);
            Check("regulation", r[2], n.RegulationNumber);
            Check("description", r[4], n.ProductDescription);
            Check("tradeName", r[5], n.TradeName);
            Check("class", r[6], n.RecallClass);
            Check("fei", r[10], n.FeiNumber);
            Check("firm", r[11], n.FirmName);
            Check("reason", r[12], n.ManufacturerRecallReason);
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(10)) + $"\n({problems.Count} problems)");
    }
}

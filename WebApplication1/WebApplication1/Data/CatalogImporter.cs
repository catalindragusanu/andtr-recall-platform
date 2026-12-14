using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Data;

public record ImportResult(int Read, int Inserted, int Updated, int Unchanged, int Rejected, List<string> Errors)
{
    public override string ToString() =>
        $"read={Read} inserted={Inserted} updated={Updated} unchanged={Unchanged} rejected={Rejected}";
}

/// <summary>
/// Repeatable import of the recall catalogue. Each row gets a stable SourceKey
/// (RecallNumber|ProductCode) so re-running updates rather than duplicates. One recall may legitimately
/// appear several times with different product codes; the same (recall, product code) twice in one file
/// is reported as a duplicate and the first row wins.
/// </summary>
public class CatalogImporter(ApplicationDbContext db)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private record Row(
        string? ProductCode, string? ProductCodeName, string? RegulationNumber, string? WebAddress,
        string? RecallNumber, string? ProductDescription, string? TradeName, string? RecallClass,
        string? CenterClassificationDate, string? PostedInternetDate, string? TerminationDate,
        string? FeiNumber, string? FirmName, string? ManufacturerRecallReason);

    public async Task<ImportResult> ImportFileAsync(string path, string sourceLabel, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(path);
        var rows = await JsonSerializer.DeserializeAsync<List<Row>>(stream, Json, ct) ?? [];
        return await ImportAsync(rows, sourceLabel, ct);
    }

    public async Task<ImportResult> ImportJsonAsync(string json, string sourceLabel, CancellationToken ct = default)
    {
        var rows = JsonSerializer.Deserialize<List<Row>>(json, Json) ?? [];
        return await ImportAsync(rows, sourceLabel, ct);
    }

    private async Task<ImportResult> ImportAsync(List<Row> rows, string sourceLabel, CancellationToken ct)
    {
        sourceLabel = sourceLabel.Length > 100 ? sourceLabel[..100] : sourceLabel;   // ImportSource column is 100 characters
        var errors = new List<string>();
        int inserted = 0, updated = 0, unchanged = 0, rejected = 0;
        var existing = (await db.Notices.ToListAsync(ct)).ToDictionary(n => n.SourceKey, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            if (r is null) { rejected++; errors.Add($"Row {i + 1}: empty row"); continue; }
            var recall = Clean(r.RecallNumber);
            if (recall is null) { rejected++; errors.Add($"Row {i + 1}: missing recall number"); continue; }
            var key = $"{recall}|{Clean(r.ProductCode) ?? ""}";
            if (key.Length > 80) { rejected++; errors.Add($"Row {i + 1}: key too long"); continue; }
            if (!seen.Add(key)) { rejected++; errors.Add($"Row {i + 1}: duplicate source key {key}"); continue; }
            var tooLong = TooLong(r);
            if (tooLong is not null) { rejected++; errors.Add($"Row {i + 1} ({key}): {tooLong} is too long"); continue; }
            var cls = Clean(r.RecallClass);
            if (cls is not null && cls is not ("1" or "2" or "3")) { rejected++; errors.Add($"Row {i + 1} ({key}): invalid recall class '{cls}'"); continue; }

            var candidate = new Notice
            {
                SourceKey = key, RecallNumber = recall, ProductCode = Clean(r.ProductCode),
                ProductCodeName = Clean(r.ProductCodeName), RegulationNumber = Clean(r.RegulationNumber),
                WebAddress = Clean(r.WebAddress), ProductDescription = Clean(r.ProductDescription),
                TradeName = Clean(r.TradeName), RecallClass = cls,
                CenterClassificationDate = Date(r.CenterClassificationDate), PostedInternetDate = Date(r.PostedInternetDate),
                TerminationDate = Date(r.TerminationDate), FeiNumber = Clean(r.FeiNumber),
                FirmName = Clean(r.FirmName), ManufacturerRecallReason = Clean(r.ManufacturerRecallReason),
                ImportSource = sourceLabel,
            };

            if (!existing.TryGetValue(key, out var current))
            {
                db.Notices.Add(candidate); inserted++;
            }
            else if (Differs(current, candidate))
            {
                Copy(candidate, current); updated++;
            }
            else unchanged++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new ImportResult(rows.Count, inserted, updated, unchanged, rejected, errors);
    }

    private static string? TooLong(Row r) =>
        Over(r.RecallNumber, 30, "recall number") ?? Over(r.ProductCode, 20, "product code") ?? Over(r.ProductCodeName, 200, "product code name") ??
        Over(r.RegulationNumber, 30, "regulation number") ?? Over(r.WebAddress, 400, "web address") ?? Over(r.TradeName, 300, "trade name") ??
        Over(r.FeiNumber, 30, "FEI number") ?? Over(r.FirmName, 300, "firm name");

    private static string? Over(string? v, int max, string name) => v is not null && v.Trim().Length > max ? name : null;

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static DateTime? Date(string? s) =>
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.Date : null;

    private static bool Differs(Notice a, Notice b) =>
        a.ProductCodeName != b.ProductCodeName || a.RegulationNumber != b.RegulationNumber || a.WebAddress != b.WebAddress ||
        a.ProductDescription != b.ProductDescription || a.TradeName != b.TradeName || a.RecallClass != b.RecallClass ||
        a.CenterClassificationDate != b.CenterClassificationDate || a.PostedInternetDate != b.PostedInternetDate ||
        a.TerminationDate != b.TerminationDate || a.FeiNumber != b.FeiNumber || a.FirmName != b.FirmName ||
        a.ManufacturerRecallReason != b.ManufacturerRecallReason;

    private static void Copy(Notice from, Notice to)
    {
        to.ProductCodeName = from.ProductCodeName; to.RegulationNumber = from.RegulationNumber; to.WebAddress = from.WebAddress;
        to.ProductDescription = from.ProductDescription; to.TradeName = from.TradeName; to.RecallClass = from.RecallClass;
        to.CenterClassificationDate = from.CenterClassificationDate; to.PostedInternetDate = from.PostedInternetDate;
        to.TerminationDate = from.TerminationDate; to.FeiNumber = from.FeiNumber; to.FirmName = from.FirmName;
        to.ManufacturerRecallReason = from.ManufacturerRecallReason; to.ImportSource = from.ImportSource;
        to.ImportedAt = DateTime.UtcNow;
    }
}

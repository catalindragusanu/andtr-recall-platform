using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Data;
using WebApplication1.Services;

namespace WebApplication1.Tests;

public class ImportAndSearchTests(AppFactory f) : IClassFixture<AppFactory>, IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;
    // Runs after every test, pass or fail, so test rows can never pollute the shared fixture.
    public async Task DisposeAsync() => await f.WithDb(async db =>
    {
        await db.Notices.Where(n => n.RecallNumber.StartsWith("Z-TEST") || n.RecallNumber.StartsWith("Z-CASE")).ExecuteDeleteAsync();
        return 0;
    });

    [Fact]
    public async Task Import_loads_all_rows_and_keeps_multiple_product_codes_per_recall()
    {
        var (rows, recalls, multi) = await f.WithDb(async db => (
            await db.Notices.CountAsync(),
            await db.Notices.Select(n => n.RecallNumber).Distinct().CountAsync(),
            await db.Notices.GroupBy(n => n.RecallNumber).CountAsync(g => g.Count() > 1)));
        Assert.Equal(616, rows);
        Assert.Equal(583, recalls);   // 33 recall numbers legitimately repeat with different product codes
        Assert.Equal(33, multi);
    }

    [Fact]
    public async Task Repeat_import_is_idempotent()
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var before = await db.Notices.CountAsync();
        var file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WebApplication1", "Data", "SeedData", "fda-notices.json");
        var r = await new CatalogImporter(db).ImportFileAsync(file, "test");
        Assert.Equal(before, await db.Notices.CountAsync());
        Assert.Equal(0, r.Inserted);
        Assert.Equal(0, r.Rejected);
        Assert.Equal(616, r.Unchanged);
    }

    [Fact]
    public async Task Import_reports_duplicates_invalid_class_and_updates_changed_rows()
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var imp = new CatalogImporter(db);
        var json = """
        [{"recallNumber":"Z-TEST-1","productCode":"AAA","recallClass":"2","firmName":"Acme","centerClassificationDate":"2024-01-01"},
         {"recallNumber":"Z-TEST-1","productCode":"AAA","recallClass":"2"},
         {"recallNumber":"Z-TEST-1","productCode":"BBB","recallClass":"1"},
         {"recallNumber":"","productCode":"CCC"},
         {"recallNumber":"Z-TEST-2","productCode":"AAA","recallClass":"9"}]
        """;
        var r = await imp.ImportJsonAsync(json, "test");
        Assert.Equal(2, r.Inserted);
        Assert.Equal(3, r.Rejected);
        var r2 = await imp.ImportJsonAsync(json.Replace("\"Acme\"", "\"Acme Corp\""), "test");
        Assert.Equal(1, r2.Updated);
        Assert.Equal(0, r2.Inserted);
    }

    private NoticeSearchService Svc(IServiceScope s) => s.ServiceProvider.GetRequiredService<NoticeSearchService>();

    [Fact]
    public async Task Exact_search_finds_matches_and_typo_falls_back_to_fuzzy()
    {
        using var s = f.Services.CreateScope();
        var exact = await Svc(s).SearchAsync(new NoticeSearchQuery { Q = "cardioplegia" });
        Assert.True(exact.Total > 0);
        Assert.False(exact.UsedFuzzy);
        var typo = await Svc(s).SearchAsync(new NoticeSearchQuery { Q = "cardioplegai" });
        Assert.True(typo.UsedFuzzy);
        Assert.True(typo.Total > 0);
        var nonsense = await Svc(s).SearchAsync(new NoticeSearchQuery { Q = "qqqqzzzzxxxx" });
        Assert.Equal(0, nonsense.Total);
        Assert.Equal(0, NoticeSearchService.MaxDistance("abc")); // short words are never fuzzy
    }

    [Fact]
    public async Task Wildcard_characters_are_treated_literally()
    {
        using var s = f.Services.CreateScope();
        var r = await Svc(s).SearchAsync(new NoticeSearchQuery { Q = "%" });
        Assert.True(r.Total < 616);
    }

    [Fact]
    public async Task Class_filter_and_inclusive_date_boundaries()
    {
        using var s = f.Services.CreateScope();
        var cls = await Svc(s).SearchAsync(new NoticeSearchQuery { RecallClass = "1" });
        Assert.Equal(175, cls.Total);
        Assert.All(cls.Items, n => Assert.Equal("1", n.RecallClass));

        var day = await f.WithDb(db => db.Notices.Where(n => n.CenterClassificationDate != null).Select(n => n.CenterClassificationDate!.Value).FirstAsync());
        var same = await Svc(s).SearchAsync(new NoticeSearchQuery { From = day, To = day });
        Assert.True(same.Total >= 1);
        Assert.All(same.Items, n => Assert.Equal(day.Date, n.CenterClassificationDate));
        var before = await Svc(s).SearchAsync(new NoticeSearchQuery { To = day.AddDays(-1), From = day.AddDays(-1) });
        Assert.All(before.Items, n => Assert.Equal(day.AddDays(-1).Date, n.CenterClassificationDate));
    }

    [Theory]
    [InlineData("date_desc")] [InlineData("date_asc")] [InlineData("class_asc")] [InlineData("class_desc")]
    public async Task Paging_is_stable_with_no_duplicates_or_gaps(string sort)
    {
        using var s = f.Services.CreateScope();
        var seen = new List<int>();
        var page = 1;
        NoticeSearchResult r;
        do { r = await Svc(s).SearchAsync(new NoticeSearchQuery { Sort = sort, Page = page++ }); seen.AddRange(r.Items.Select(n => n.NoticeId)); }
        while (page <= r.TotalPages);
        Assert.Equal(616, seen.Count);
        Assert.Equal(616, seen.Distinct().Count());
    }

    [Fact]
    public async Task Sort_by_date_and_class_orders_correctly()
    {
        using var s = f.Services.CreateScope();
        var asc = (await Svc(s).SearchAsync(new NoticeSearchQuery { Sort = "date_asc" })).Items.Select(n => n.CenterClassificationDate).ToList();
        Assert.Equal(asc.OrderBy(d => d), asc);
        var cls = (await Svc(s).SearchAsync(new NoticeSearchQuery { Sort = "class_desc" })).Items.Select(n => n.RecallClass).ToList();
        Assert.Equal(cls.OrderByDescending(c => c), cls);
    }

    [Fact]
    public async Task Import_is_case_insensitive_on_keys_and_rejects_overlong_fields_per_row()
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var imp = new CatalogImporter(db);
        await imp.ImportJsonAsync("[{\"recallNumber\":\"Z-CASE-1\",\"productCode\":\"ABC\",\"recallClass\":\"2\"}]", "t");
        var r = await imp.ImportJsonAsync("""
            [{"recallNumber":"Z-CASE-1","productCode":"abc","recallClass":"2"},
             {"recallNumber":"Z-CASE-2-0123456789012345678901","productCode":"X"},
             {"recallNumber":"Z-CASE-3","productCode":"OK"}]
            """, "t");
        Assert.Equal(1, r.Inserted);     // only Z-CASE-3; no unique-key crash
        Assert.Equal(1, r.Rejected);     // overlong recall number rejected, others still imported
    }

    [Fact]
    public async Task Fuzzy_search_covers_reason_and_recall_number_fields()
    {
        using var s = f.Services.CreateScope();
        var reason = await f.WithDb(db => db.Notices.Where(n => n.ManufacturerRecallReason != null && n.ManufacturerRecallReason.Contains("seal")).Select(n => n.TradeName).FirstAsync());
        var r = await Svc(s).SearchAsync(new NoticeSearchQuery { Q = $"{reason!.Split(' ')[0]} sael" });
        Assert.True(r.Total > 0);
    }

    [Fact]
    public async Task Fuzzy_search_matches_a_recall_number_typo_on_its_own()
    {
        using var s = f.Services.CreateScope();
        var r = await Svc(s).SearchAsync(new NoticeSearchQuery { Q = "Z-0362-2016" });   // real number is Z-0361-2016
        Assert.True(r.UsedFuzzy);
        Assert.Contains(r.Items, n => n.RecallNumber == "Z-0361-2016");
    }

    [Fact]
    public async Task Import_survives_null_rows_and_overlong_source_labels()
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var r = await new CatalogImporter(db).ImportJsonAsync("[null, {\"recallNumber\":\"Z-TEST-9\",\"productCode\":\"ABC\"}]", new string('x', 300));
        Assert.Equal(1, r.Inserted);
        Assert.Equal(1, r.Rejected);
    }
}

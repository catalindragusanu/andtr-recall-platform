namespace WebApplication1.Tests;

public class SearchPageTests(AppFactory f) : IClassFixture<AppFactory>
{
    // Regression: the controller once ignored query-string filters (parameter/property name clash).
    [Fact]
    public async Task Search_page_applies_query_string_filters_and_pager_keeps_them()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var all = await c.GetStringAsync("/Notices");
        Assert.Contains("616 notices found", all);
        Assert.Contains("<span class=\"page-link\" aria-disabled=\"true\">Previous</span>", all);
        Assert.Contains("aria-current=\"page\">Page 1 of", all);
        var last = await c.GetStringAsync("/Notices?page=99999");
        Assert.Contains("<span class=\"page-link\" aria-disabled=\"true\">Next</span>", last);
        var cls = await c.GetStringAsync("/Notices?recallClass=1&sort=class_desc");
        Assert.Contains("175 notices found", cls);
        Assert.Contains("recallClass=1", cls);   // pager links preserve the filter
        var typo = await c.GetStringAsync("/Notices?q=cardioplegai");
        Assert.Contains("similar spellings", typo);
    }
}

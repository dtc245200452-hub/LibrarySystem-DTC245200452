using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using Xunit;

namespace Library.E2ETests;

/// <summary>
/// Kiểm thử E2E trên trình duyệt thật bằng Playwright.
/// Cần chạy WebClient (http://localhost:5001) và cài trình duyệt 1 lần:
///   pwsh tests/Library.E2ETests/bin/Release/net10.0/playwright.ps1 install chromium
/// </summary>
public class WebClientE2ETests
{
    private static string BaseUrl =>
        Environment.GetEnvironmentVariable("E2E_BASE_URL") ?? "http://localhost:5001";

    [Fact]
    public async Task CatalogPage_ShouldLoadAndDisplaySeedBooks()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();

        await page.GotoAsync(BaseUrl);
        var content = await page.ContentAsync();

        Assert.Contains("Kho sách", content, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Designing Data-Intensive Applications", content);
        Assert.Contains("The Pragmatic Programmer", content);
    }

    [Fact]
    public async Task GraphqlExplorer_ShouldExecutePresetQueryAndRenderJson()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();

        await page.GotoAsync($"{BaseUrl}/GraphqlExplorer");
        await page.RunAndWaitForResponseAsync(
            () => page.ClickAsync("#btnRunGql"),
            r => r.Url.Contains("handler=Execute") && r.Status == 200);

        string? output = null;
        for (int i = 0; i < 20; i++)
        {
            output = await page.TextContentAsync("#gqlOutput");
            if (output?.Contains("availableCopies") == true) break;
            await Task.Delay(150);
        }

        Assert.NotNull(output);
        Assert.Contains("\"data\"", output!);
        Assert.Contains("availableCopies", output);
    }

    [Fact]
    public async Task AllPages_ShouldReturn200WithZeroPageErrors_AndSystemMonitorShouldHidePrivateStatsWhenUnauthenticated()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();

        var pageErrors = new List<string>();
        page.PageError += (_, err) => pageErrors.Add(err);

        foreach (var path in new[] { "/", "/Reservations", "/UserReservations", "/SystemMonitor", "/GraphqlExplorer" })
        {
            var resp = await page.GotoAsync($"{BaseUrl}{path}");
            Assert.NotNull(resp);
            Assert.Equal(200, resp!.Status);
        }

        Assert.Empty(pageErrors);

        // Verify truthful unauthenticated state on SystemMonitor (check rendered text, not raw HTML tags)
        await page.GotoAsync($"{BaseUrl}/SystemMonitor");
        var monitorText = await page.InnerTextAsync("body");
        Assert.Contains("Cần đăng nhập Thủ thư", monitorText);
    }

    [Fact]
    public async Task SearchInput_WithXssPayload_ShouldNotExecuteScriptOrOpenDialog()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();

        var dialogTriggered = false;
        page.Dialog += async (_, dialog) =>
        {
            dialogTriggered = true;
            await dialog.DismissAsync();
        };

        var xss = Uri.EscapeDataString("<script>alert('xss')</script>");
        var resp = await page.GotoAsync($"{BaseUrl}/?SearchTerm={xss}");
        Assert.NotNull(resp);
        Assert.Equal(200, resp!.Status);
        await Task.Delay(300);

        Assert.False(dialogTriggered);
    }

    [Fact]
    public async Task CatalogPage_ShouldHaveZeroCriticalAccessibilityViolations()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
        var page = await browser.NewPageAsync();

        await page.GotoAsync(BaseUrl);
        var axeResult = await page.RunAxe();

        var criticalViolations = axeResult.Violations
            .Where(v => string.Equals(v.Impact, "critical", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.Empty(criticalViolations);
    }
}

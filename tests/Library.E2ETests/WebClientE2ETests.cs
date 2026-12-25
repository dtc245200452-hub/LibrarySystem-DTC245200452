using Microsoft.Playwright;
using Xunit;

namespace Library.E2ETests;

/// <summary>
/// Kiem thu E2E tren trinh duyet that bang Playwright.
/// Can chay WebClient (http://localhost:5001) va cai trinh duyet 1 lan:
///   pwsh tests/Library.E2ETests/bin/Debug/net10.0/playwright.ps1 install chromium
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

        Assert.Contains("Kho Sách", content);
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
}

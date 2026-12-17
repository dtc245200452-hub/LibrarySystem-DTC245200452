using System.Text.Json;
using System.Text.Json.Serialization;
using Library.Contracts.DTOs;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class SystemMonitorModel : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<SystemMonitorModel> _logger;

    public SystemMonitorModel(IHttpClientFactory httpClientFactory, IConfiguration config, ILogger<SystemMonitorModel> logger)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    public string OverallHealth { get; set; } = "Unknown";
    public string RawHealthJson { get; set; } = "{}";
    public LibraryStatsDto? Stats { get; set; }
    public List<AuditLogDto> AuditLogs { get; set; } = new();

    public async Task OnGetAsync()
    {
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            var apiKey = _config["Auth:LibrarianApiKey"] ?? "ictu-de20-librarian-key-2026";

            var healthRes = await client.GetAsync("/healthz");
            RawHealthJson = await healthRes.Content.ReadAsStringAsync();
            try
            {
                using var doc = JsonDocument.Parse(RawHealthJson);
                if (doc.RootElement.TryGetProperty("status", out var st))
                {
                    OverallHealth = st.GetString() ?? "Unknown";
                }
            }
            catch { OverallHealth = healthRes.IsSuccessStatusCode ? "Healthy" : "Unhealthy"; }

            using var statsReq = new HttpRequestMessage(HttpMethod.Get, "/stats");
            statsReq.Headers.Add("X-Api-Key", apiKey);
            var statsRes = await client.SendAsync(statsReq);
            if (statsRes.IsSuccessStatusCode)
            {
                Stats = JsonSerializer.Deserialize<LibraryStatsDto>(await statsRes.Content.ReadAsStringAsync(), JsonOptions);
            }

            using var auditReq = new HttpRequestMessage(HttpMethod.Get, "/audit-logs?limit=30");
            auditReq.Headers.Add("X-Api-Key", apiKey);
            var auditRes = await client.SendAsync(auditReq);
            if (auditRes.IsSuccessStatusCode)
            {
                AuditLogs = JsonSerializer.Deserialize<List<AuditLogDto>>(await auditRes.Content.ReadAsStringAsync(), JsonOptions) ?? new();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading system monitor data");
            OverallHealth = "Unreachable";
            RawHealthJson = $"{{\"error\": \"{ex.Message}\"}}";
        }
    }
}

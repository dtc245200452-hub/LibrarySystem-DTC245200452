using System.Net.Http.Headers;
using System.Text.Json;
using Library.Contracts.DTOs;
using Library.Contracts.Serialization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class SystemMonitorModel : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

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
    public bool IsLibrarianAuthenticated { get; set; }

    public async Task OnGetAsync()
    {
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");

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

            var token = User.FindFirst("access_token")?.Value;
            IsLibrarianAuthenticated = User.Identity?.IsAuthenticated == true
                                       && User.IsInRole("Librarian")
                                       && !string.IsNullOrWhiteSpace(token);

            if (!IsLibrarianAuthenticated)
            {
                return;
            }

            using var statsReq = new HttpRequestMessage(HttpMethod.Get, "/stats");
            statsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var statsRes = await client.SendAsync(statsReq);
            if (statsRes.IsSuccessStatusCode)
            {
                Stats = JsonSerializer.Deserialize<LibraryStatsDto>(await statsRes.Content.ReadAsStringAsync(), JsonOptions);
            }

            using var auditReq = new HttpRequestMessage(HttpMethod.Get, "/audit-logs?limit=30");
            auditReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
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
            RawHealthJson = JsonSerializer.Serialize(new { error = "Không thể kết nối tới Library API." });
        }
    }
}

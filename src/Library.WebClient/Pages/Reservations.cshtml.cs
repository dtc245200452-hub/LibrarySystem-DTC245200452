using System.Net.Http.Headers;
using System.Text.Json;
using Library.Contracts.DTOs;
using Library.Contracts.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class ReservationsModel : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<ReservationsModel> _logger;

    public ReservationsModel(IHttpClientFactory httpClientFactory, IConfiguration config, ILogger<ReservationsModel> logger)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    public List<ReservationDto> Reservations { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string RoleMode { get; set; } = "Librarian";

    [BindProperty(SupportsGet = true)]
    public string? StatusFilter { get; set; }

    [TempData]
    public string? AlertMessage { get; set; }

    [TempData]
    public string? AlertType { get; set; }

    public async Task OnGetAsync()
    {
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            var url = string.IsNullOrWhiteSpace(StatusFilter)
                ? "/reservations?pageSize=100"
                : $"/reservations?status={Uri.EscapeDataString(StatusFilter)}&pageSize=100";

            var res = await client.GetAsync(url);
            if (res.IsSuccessStatusCode)
            {
                var json = await res.Content.ReadAsStringAsync();
                Reservations = JsonSerializer.Deserialize<List<ReservationDto>>(json, JsonOptions) ?? new();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading reservations");
            AlertMessage = "Không thể tải danh sách đặt mượn từ Library API.";
            AlertType = "danger";
        }
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id, string roleMode)
    {
        return await ExecutePutAsync($"/reservations/{id}/cancel", requireLibrarianKey: false,
            "Đã hủy yêu cầu đặt mượn thành công!", roleMode);
    }

    public async Task<IActionResult> OnPostBorrowAsync(Guid id, string roleMode)
    {
        return await ExecutePutAsync($"/reservations/{id}/borrow", requireLibrarianKey: true,
            "Thủ thư đã xác nhận giao sách cho độc giả thành công!", roleMode);
    }

    public async Task<IActionResult> OnPostReturnAsync(Guid id, string roleMode)
    {
        return await ExecutePutAsync($"/reservations/{id}/return", requireLibrarianKey: true,
            "Thủ thư đã ghi nhận trả sách và hoàn lại tồn kho nguyên tử!", roleMode);
    }

    private async Task<IActionResult> ExecutePutAsync(string path, bool requireLibrarianKey, string successMsg, string roleMode)
    {
        string? bearerToken = null;
        if (requireLibrarianKey)
        {
            bearerToken = User.FindFirst("access_token")?.Value;
            if (User.Identity?.IsAuthenticated != true || !User.IsInRole("Librarian") || string.IsNullOrWhiteSpace(bearerToken))
            {
                AlertMessage = "Thao tác này yêu cầu đăng nhập vai trò Thủ thư (bấm nút 'Đăng nhập Thủ thư' trên thanh menu).";
                AlertType = "warning";
                return RedirectToPage(new { RoleMode = roleMode, StatusFilter });
            }
        }

        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            using var req = new HttpRequestMessage(HttpMethod.Put, path);
            req.Headers.Add("X-Correlation-Id", $"web-{Guid.NewGuid():N}"[..16]);
            if (requireLibrarianKey && !string.IsNullOrWhiteSpace(bearerToken))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
            }

            var response = await client.SendAsync(req);
            if (response.IsSuccessStatusCode)
            {
                AlertMessage = successMsg;
                AlertType = "success";
            }
            else
            {
                var err = await response.Content.ReadAsStringAsync();
                AlertMessage = $"Thao tác thất bại ({(int)response.StatusCode}): {err}";
                AlertType = "danger";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing PUT {Path}", path);
            AlertMessage = "Lỗi kết nối tới Library API.";
            AlertType = "danger";
        }

        return RedirectToPage(new { RoleMode = roleMode, StatusFilter });
    }
}

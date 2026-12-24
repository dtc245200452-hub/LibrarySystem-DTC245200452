using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Library.Contracts.DTOs;
using Library.Contracts.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class IndexModel : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<IndexModel> _logger;

    public IndexModel(IHttpClientFactory httpClientFactory, IConfiguration config, ILogger<IndexModel> logger)
    {
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    public List<BookListDto> Books { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public List<UserDto> Readers { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? SearchTerm { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? SelectedCategory { get; set; }

    [TempData]
    public string? AlertMessage { get; set; }

    [TempData]
    public string? AlertType { get; set; }

    public async Task OnGetAsync()
    {
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");

            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(SearchTerm))
                query.Add($"search={Uri.EscapeDataString(SearchTerm)}");
            if (!string.IsNullOrWhiteSpace(SelectedCategory))
                query.Add($"category={Uri.EscapeDataString(SelectedCategory)}");

            var booksUrl = query.Count > 0 ? "/books?" + string.Join("&", query) : "/books";

            var booksTask = client.GetAsync(booksUrl);
            var categoriesTask = client.GetAsync("/books/categories");
            var usersTask = client.GetAsync("/users?role=Reader");

            await Task.WhenAll(booksTask, categoriesTask, usersTask);

            if (booksTask.Result.IsSuccessStatusCode)
            {
                var json = await booksTask.Result.Content.ReadAsStringAsync();
                Books = JsonSerializer.Deserialize<List<BookListDto>>(json, JsonOptions) ?? new();
            }

            if (categoriesTask.Result.IsSuccessStatusCode)
            {
                var json = await categoriesTask.Result.Content.ReadAsStringAsync();
                Categories = JsonSerializer.Deserialize<List<string>>(json, JsonOptions) ?? new();
            }

            if (usersTask.Result.IsSuccessStatusCode)
            {
                var json = await usersTask.Result.Content.ReadAsStringAsync();
                Readers = JsonSerializer.Deserialize<List<UserDto>>(json, JsonOptions) ?? new();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading catalog data from LibraryApi");
            AlertMessage = "Không thể kết nối tới Library API. Hãy kiểm tra trạng thái container library-api.";
            AlertType = "danger";
        }
    }

    // Proxy gọi GET /books/{id} cho Modal Chi tiết sách (CN-01 & API-02)
    public async Task<IActionResult> OnGetBookDetailAsync(Guid id)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            var response = await client.GetAsync($"/books/{id}");
            var body = await response.Content.ReadAsStringAsync();
            return new ContentResult
            {
                StatusCode = (int)response.StatusCode,
                Content = body,
                ContentType = "application/json; charset=utf-8"
            };
        }
        catch
        {
            return StatusCode(502, new { message = "Không thể kết nối tới Library API." });
        }
    }

    public async Task<IActionResult> OnPostReserveAsync(Guid bookId, Guid userId, int priority = 1)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            var correlationId = $"web-{Guid.NewGuid():N}"[..16];

            using var request = new HttpRequestMessage(HttpMethod.Post, "/reservations")
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new CreateReservationRequest(bookId, userId, priority)),
                    Encoding.UTF8,
                    "application/json")
            };
            request.Headers.Add("X-Correlation-Id", correlationId);

            var response = await client.SendAsync(request);
            if (response.StatusCode == System.Net.HttpStatusCode.Accepted)
            {
                var json = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<ReservationStatusResponse>(json, JsonOptions);
                AlertMessage = $"Đã gửi yêu cầu đặt mượn (Ưu tiên P{result?.Priority ?? priority})! Mã đơn: {result?.Id} | CorrelationId: {result?.CorrelationId ?? correlationId}.";
                AlertType = "success";
                return RedirectToPage("/Reservations");
            }

            var error = await response.Content.ReadAsStringAsync();
            AlertMessage = $"Không thể đặt sách ({(int)response.StatusCode}): {error}";
            AlertType = "danger";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error posting reservation");
            AlertMessage = $"Lỗi kết nối khi gửi yêu cầu đặt mượn: {ex.Message}";
            AlertType = "danger";
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddBookAsync(
        string title,
        string author,
        string? isbn,
        string? category,
        string? description,
        int publishYear,
        int totalCopies)
    {
        var token = User.FindFirst("access_token")?.Value;
        if (User.Identity?.IsAuthenticated != true || !User.IsInRole("Librarian") || string.IsNullOrWhiteSpace(token))
        {
            AlertMessage = "Vui lòng đăng nhập tài khoản Thủ thư (nút 'Đăng nhập Thủ thư' trên thanh menu) để thêm sách mới.";
            AlertType = "warning";
            return RedirectToPage();
        }

        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            var payload = new CreateBookRequest(title, author, isbn, category, description, publishYear, totalCopies);

            using var request = new HttpRequestMessage(HttpMethod.Post, "/books")
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                AlertMessage = $"Thủ thư đã thêm đầu sách '{title}' ({totalCopies} bản) thành công!";
                AlertType = "success";
            }
            else
            {
                var err = await response.Content.ReadAsStringAsync();
                AlertMessage = $"Không thể thêm sách ({(int)response.StatusCode}): {err}";
                AlertType = "danger";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding book");
            AlertMessage = "Lỗi kết nối khi thêm sách vào Library API.";
            AlertType = "danger";
        }

        return RedirectToPage();
    }
}

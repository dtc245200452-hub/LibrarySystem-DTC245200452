using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Library.Contracts.DTOs;
using Library.Contracts.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class AuthModel : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = LibraryJsonOptions.Default;
    private readonly IHttpClientFactory _httpClientFactory;

    public AuthModel(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    [TempData]
    public string? AlertMessage { get; set; }

    [TempData]
    public string? AlertType { get; set; }

    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostLoginAsync(string username, string password, string? returnUrl)
    {
        var safeReturn = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            using var content = new StringContent(
                JsonSerializer.Serialize(new LoginRequest(username, password)),
                Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync("/auth/login", content);
            if (!response.IsSuccessStatusCode)
            {
                AlertMessage = "Đăng nhập Thủ thư thất bại: sai tên đăng nhập hoặc mật khẩu.";
                AlertType = "danger";
                return LocalRedirect(safeReturn);
            }

            var json = await response.Content.ReadAsStringAsync();
            var login = JsonSerializer.Deserialize<LoginResponse>(json, JsonOptions);
            if (login is null || string.IsNullOrWhiteSpace(login.AccessToken))
            {
                AlertMessage = "Không nhận được JWT token từ Library API.";
                AlertType = "danger";
                return LocalRedirect(safeReturn);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, login.DisplayName ?? "Thủ thư Thư viện ICTU"),
                new(ClaimTypes.Role, login.Role),
                new("access_token", login.AccessToken)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc = login.ExpiresAtUtc
                });

            AlertMessage = $"Đã đăng nhập vai trò {login.Role} thành công (JWT HttpOnly Cookie).";
            AlertType = "success";
            return LocalRedirect(safeReturn);
        }
        catch
        {
            AlertMessage = "Không thể kết nối tới Library API để đăng nhập.";
            AlertType = "danger";
            return LocalRedirect(safeReturn);
        }
    }

    public async Task<IActionResult> OnPostLogoutAsync(string? returnUrl)
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        AlertMessage = "Đã đăng xuất khỏi vai trò Thủ thư.";
        AlertType = "info";
        var safeReturn = Url.IsLocalUrl(returnUrl) ? returnUrl! : "/";
        return LocalRedirect(safeReturn);
    }
}

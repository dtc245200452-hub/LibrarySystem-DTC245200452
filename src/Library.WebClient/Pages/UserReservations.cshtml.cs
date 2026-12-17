using System.Text.Json;
using System.Text.Json.Serialization;
using Library.Contracts.DTOs;
using Library.Contracts.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class UserReservationsModel : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<UserReservationsModel> _logger;

    public UserReservationsModel(IHttpClientFactory httpClientFactory, ILogger<UserReservationsModel> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public List<UserDto> Readers { get; set; } = new();
    public List<ReservationDto> UserReservations { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public Guid? SelectedUserId { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool OnlyActive { get; set; }

    public string SelectedUserDisplay { get; set; } = "Chưa chọn độc giả";

    public async Task OnGetAsync()
    {
        try
        {
            var client = _httpClientFactory.CreateClient("LibraryApi");
            var usersRes = await client.GetAsync("/users?role=Reader");
            if (usersRes.IsSuccessStatusCode)
            {
                var uJson = await usersRes.Content.ReadAsStringAsync();
                Readers = JsonSerializer.Deserialize<List<UserDto>>(uJson, JsonOptions) ?? new();
            }

            if (Readers.Count == 0)
            {
                return;
            }

            var targetUser = SelectedUserId.HasValue
                ? Readers.FirstOrDefault(u => u.Id == SelectedUserId.Value) ?? Readers[0]
                : Readers[0];

            SelectedUserId = targetUser.Id;
            SelectedUserDisplay = $"{targetUser.FullName} ({targetUser.StudentCode})";

            var response = await client.GetAsync($"/users/{targetUser.Id}/reservations");
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var all = JsonSerializer.Deserialize<List<ReservationDto>>(json, JsonOptions) ?? new();
                UserReservations = OnlyActive
                    ? all.Where(r => r.Status is ReservationStatus.Pending or ReservationStatus.Reserved or ReservationStatus.Borrowed).ToList()
                    : all;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching user reservations");
        }
    }
}

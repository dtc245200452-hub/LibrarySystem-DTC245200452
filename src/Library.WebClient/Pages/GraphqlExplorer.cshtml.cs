using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Library.Contracts.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class GraphqlExplorerModel : PageModel
{
    public sealed record GraphqlProxyRequest(string? Query);

    private readonly IHttpClientFactory _httpClientFactory;

    public GraphqlExplorerModel(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostExecuteAsync()
    {
        try
        {
            var payload = await JsonSerializer.DeserializeAsync<GraphqlProxyRequest>(
                Request.Body,
                LibraryJsonOptions.Default,
                HttpContext.RequestAborted);

            if (payload is null || string.IsNullOrWhiteSpace(payload.Query))
            {
                return new JsonResult(new { errors = new[] { new { message = "Trường 'query' là bắt buộc." } } })
                {
                    StatusCode = StatusCodes.Status400BadRequest
                };
            }

            var sanitizedBody = JsonSerializer.Serialize(new { query = payload.Query }, LibraryJsonOptions.Default);

            var client = _httpClientFactory.CreateClient("LibraryApi");
            using var req = new HttpRequestMessage(HttpMethod.Post, "/graphql")
            {
                Content = new StringContent(sanitizedBody, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("X-Correlation-Id", $"gql-{Guid.NewGuid():N}"[..16]);

            var token = User.FindFirst("access_token")?.Value;
            if (!string.IsNullOrWhiteSpace(token))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            var response = await client.SendAsync(req, HttpContext.RequestAborted);
            await using var stream = await response.Content.ReadAsStreamAsync(HttpContext.RequestAborted);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: HttpContext.RequestAborted);

            return new JsonResult(doc.RootElement.Clone())
            {
                StatusCode = (int)response.StatusCode
            };
        }
        catch (JsonException)
        {
            return new JsonResult(new { errors = new[] { new { message = "Dữ liệu JSON gửi lên không hợp lệ." } } })
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
        }
        catch
        {
            return new JsonResult(new { errors = new[] { new { message = "Không thể kết nối tới Library API." } } })
            {
                StatusCode = StatusCodes.Status502BadGateway
            };
        }
    }
}

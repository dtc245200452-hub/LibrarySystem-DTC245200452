using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Library.WebClient.Pages;

public class GraphqlExplorerModel : PageModel
{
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
            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            var rawBody = await reader.ReadToEndAsync();

            var client = _httpClientFactory.CreateClient("LibraryApi");
            using var req = new HttpRequestMessage(HttpMethod.Post, "/graphql")
            {
                Content = new StringContent(rawBody, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("X-Correlation-Id", $"gql-{Guid.NewGuid():N}"[..16]);

            var token = User.FindFirst("access_token")?.Value;
            if (!string.IsNullOrWhiteSpace(token))
            {
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            var response = await client.SendAsync(req);
            var content = await response.Content.ReadAsStringAsync();

            return new ContentResult
            {
                StatusCode = (int)response.StatusCode,
                Content = content,
                ContentType = "application/json; charset=utf-8"
            };
        }
        catch
        {
            return StatusCode(502, new { errors = new[] { new { message = "Không thể kết nối tới Library API." } } });
        }
    }
}

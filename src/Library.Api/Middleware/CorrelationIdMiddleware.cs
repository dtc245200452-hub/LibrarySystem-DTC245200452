using System.Text.RegularExpressions;
using Library.Contracts.Serialization;

namespace Library.Api.Middleware;

public partial class CorrelationIdMiddleware
{
    public const string HeaderKey = "X-Correlation-Id";
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    [GeneratedRegex("^[A-Za-z0-9\\-_]{1,64}$", RegexOptions.Compiled)]
    private static partial Regex SafeCorrelationIdRegex();

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var rawCorrelationId = context.Request.Headers[HeaderKey].FirstOrDefault();
        var correlationId = !string.IsNullOrWhiteSpace(rawCorrelationId) && SafeCorrelationIdRegex().IsMatch(rawCorrelationId)
            ? rawCorrelationId
            : Guid.NewGuid().ToString("N");

        context.Items[HeaderKey] = correlationId;
        context.Response.Headers[HeaderKey] = correlationId;

        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = LogSanitizer.Clean(correlationId, 64)
        }))
        {
            await _next(context);
        }
    }
}

using Library.Api.Auth;
using Library.Api.Graphql;
using Library.Api.Middleware;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Library.Api.Endpoints;

public static class GraphqlEndpoints
{
    public static WebApplication MapGraphqlEndpoints(this WebApplication app)
    {
        app.MapPost("/graphql", async (
            GraphqlRequest request,
            LibraryGraphqlExecutor executor,
            HttpContext httpContext,
            ILogger<Program> logger,
            CancellationToken ct) =>
        {
            var correlationId = httpContext.Items[CorrelationIdMiddleware.HeaderKey]?.ToString() ?? "N/A";
            logger.LogInformation("[CorrelationId: {CorrelationId}] Handling POST /graphql", correlationId);

            if (string.IsNullOrWhiteSpace(request.Query))
            {
                return Results.BadRequest(new GraphqlResponse(
                    null,
                    [new GraphqlError("Trường 'query' trong body JSON là bắt buộc.")]));
            }

            // Hỗ trợ cả JWT Bearer lẫn X-Api-Key cho các trường đặc quyền (summary, users)
            var isLibrarian = httpContext.User.IsInRole(LibrarianAuthConstants.LibrarianRole);
            if (!isLibrarian)
            {
                var apiKeyAuth = await httpContext.AuthenticateAsync(LibrarianAuthConstants.ApiKeyScheme);
                if (apiKeyAuth.Succeeded && apiKeyAuth.Principal?.IsInRole(LibrarianAuthConstants.LibrarianRole) == true)
                {
                    isLibrarian = true;
                }
                else
                {
                    var jwtAuth = await httpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
                    if (jwtAuth.Succeeded && jwtAuth.Principal?.IsInRole(LibrarianAuthConstants.LibrarianRole) == true)
                    {
                        isLibrarian = true;
                    }
                }
            }

            var response = await executor.ExecuteAsync(request.Query, isLibrarian, ct);
            return Results.Ok(response);
        })
        .WithTags("GraphQL")
        .WithName("ExecuteGraphqlQuery")
        .WithSummary("Truy vấn GraphQL linh hoạt chọn trường & lồng quan hệ (Bài 4: books, book, users, reservations, summary)")
        .Produces<GraphqlResponse>(StatusCodes.Status200OK)
        .Produces<GraphqlResponse>(StatusCodes.Status400BadRequest);

        return app;
    }
}

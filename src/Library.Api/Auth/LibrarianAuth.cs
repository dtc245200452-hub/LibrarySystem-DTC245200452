using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Library.Api.Auth;

public static class LibrarianAuthConstants
{
    public const string PolicyName = "Librarian";
    public const string ApiKeyScheme = "ApiKey";
    public const string ApiKeyHeaderName = "X-Api-Key";
    public const string LibrarianRole = "Librarian";
    public const string DefaultJwtSecret = "ICTU-PTUDPT-De20-Library-Jwt-Secret-Key-2026-Must-Be-Long-Enough!";
    public const string DefaultApiKey = "ictu-de20-librarian-key-2026";
    public const string DefaultUsername = "librarian";
    public const string DefaultPassword = "Librarian@2026";
}

public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IConfiguration _config;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IConfiguration config) : base(options, logger, encoder)
    {
        _config = config;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(LibrarianAuthConstants.ApiKeyHeaderName, out var providedValues))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var providedKey = providedValues.FirstOrDefault();
        var configuredKey = _config["Auth:LibrarianApiKey"] ?? LibrarianAuthConstants.DefaultApiKey;

        if (string.IsNullOrWhiteSpace(providedKey) || string.IsNullOrWhiteSpace(configuredKey))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid API key."));
        }

        var providedBytes = Encoding.UTF8.GetBytes(providedKey);
        var configuredBytes = Encoding.UTF8.GetBytes(configuredKey);

        if (!CryptographicOperations.FixedTimeEquals(providedBytes, configuredBytes))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid API key."));
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.Name, "Thủ thư Thư viện ICTU"),
            new Claim(ClaimTypes.Role, LibrarianAuthConstants.LibrarianRole),
            new Claim("auth_method", "api_key")
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

public sealed class JwtTokenService
{
    private readonly IConfiguration _config;

    public JwtTokenService(IConfiguration config)
    {
        _config = config;
    }

    public bool ValidateLibrarianCredentials(string username, string password)
    {
        var expectedUser = _config["Auth:LibrarianUsername"] ?? LibrarianAuthConstants.DefaultUsername;
        var expectedPass = _config["Auth:LibrarianPassword"] ?? LibrarianAuthConstants.DefaultPassword;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        var userMatch = string.Equals(username.Trim(), expectedUser, StringComparison.OrdinalIgnoreCase);
        var passBytes = Encoding.UTF8.GetBytes(password);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedPass);
        var passMatch = passBytes.Length == expectedBytes.Length
                        && CryptographicOperations.FixedTimeEquals(passBytes, expectedBytes);

        return userMatch && passMatch;
    }

    public (string Token, DateTime ExpiresAtUtc) GenerateLibrarianToken(string username)
    {
        var secret = _config["Auth:JwtSecret"] ?? LibrarianAuthConstants.DefaultJwtSecret;
        var issuer = _config["Auth:JwtIssuer"] ?? "Library.Api";
        var audience = _config["Auth:JwtAudience"] ?? "Library.Clients";
        var expiresAt = DateTime.UtcNow.AddHours(8);

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, username),
            new Claim(ClaimTypes.Name, "Thủ thư Thư viện ICTU"),
            new Claim(ClaimTypes.Role, LibrarianAuthConstants.LibrarianRole),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}

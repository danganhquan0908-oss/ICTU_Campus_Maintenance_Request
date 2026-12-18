using System.IdentityModel.Tokens.Jwt;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CampusMaintenance.Api.Services;

public sealed class MicrosoftAuthOptions
{
    public const string SectionName = "MicrosoftAuth";

    public bool Enabled { get; set; }
    public string TenantId { get; set; } = string.Empty;
    public string AuthorityTenant { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string CallbackPath { get; set; } = "/api/auth/microsoft/callback";
    public string StudentEmailDomain { get; set; } = "ms.ictu.edu.vn";
    public string[] AllowedDomains { get; set; } = ["ms.ictu.edu.vn", "ictu.edu.vn"];
    public string[] AllowedTenantIds { get; set; } = [];
    public string Scope { get; set; } = "openid profile email";

    public string EffectiveAuthorityTenant =>
        !string.IsNullOrWhiteSpace(AuthorityTenant) ? AuthorityTenant.Trim() : TenantId.Trim();

    public bool IsConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(EffectiveAuthorityTenant)
        && !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(ClientSecret);

    public string[] GetEffectiveAllowedTenantIds()
    {
        if (AllowedTenantIds.Length > 0)
            return AllowedTenantIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return Guid.TryParse(TenantId.Trim(), out _) ? [TenantId.Trim()] : [];
    }
}

public sealed record MicrosoftAuthorizationRequest(string AuthorizationUrl, string State, string Nonce, string CodeVerifier);
public sealed record MicrosoftIdentity(string ObjectId, string TenantId, string Email, string DisplayName, string? InferredAccountCode);

public sealed class MicrosoftSsoException(string errorCode, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string ErrorCode { get; } = errorCode;
}

public interface IMicrosoftSsoService
{
    bool IsConfigured { get; }
    string CallbackPath { get; }
    string? StudentEmailDomain { get; }

    MicrosoftAuthorizationRequest CreateAuthorizationRequest(string redirectUri);
    Task<MicrosoftIdentity> ExchangeCodeAndValidateAsync(string code, string redirectUri, string codeVerifier, string expectedNonce, CancellationToken cancellationToken = default);
}

public sealed class MicrosoftSsoService(
    IOptionsMonitor<MicrosoftAuthOptions> optionsMonitor,
    IHttpClientFactory httpClientFactory,
    ILogger<MicrosoftSsoService> logger) : IMicrosoftSsoService
{
    public const string HttpClientName = "MicrosoftOidc";

    private readonly object _configLock = new();
    private string? _cachedMetadataAddress;
    private ConfigurationManager<OpenIdConnectConfiguration>? _configurationManager;

    public bool IsConfigured => optionsMonitor.CurrentValue.IsConfigured;

    public string CallbackPath
    {
        get
        {
            var configured = optionsMonitor.CurrentValue.CallbackPath?.Trim();
            if (string.IsNullOrWhiteSpace(configured)) return "/api/auth/microsoft/callback";
            return configured.StartsWith('/') ? configured : "/" + configured;
        }
    }

    public string? StudentEmailDomain
    {
        get
        {
            var domain = optionsMonitor.CurrentValue.StudentEmailDomain?.Trim().TrimStart('@');
            return string.IsNullOrWhiteSpace(domain) ? null : domain.ToLowerInvariant();
        }
    }

    public MicrosoftAuthorizationRequest CreateAuthorizationRequest(string redirectUri)
    {
        var options = optionsMonitor.CurrentValue;
        if (!options.IsConfigured)
            throw new MicrosoftSsoException("not_configured", "Đăng nhập Microsoft chưa được cấu hình.");

        var state = CreateToken(32);
        var nonce = CreateToken(32);
        var codeVerifier = CreateToken(32);
        var codeChallenge = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));
        var scope = string.IsNullOrWhiteSpace(options.Scope) ? "openid profile email" : options.Scope.Trim();

        var endpoint = $"https://login.microsoftonline.com/{Uri.EscapeDataString(options.EffectiveAuthorityTenant)}/oauth2/v2.0/authorize";
        var url = QueryHelpers.AddQueryString(endpoint, new Dictionary<string, string?>
        {
            ["client_id"] = options.ClientId.Trim(),
            ["response_type"] = "code",
            ["redirect_uri"] = redirectUri,
            ["response_mode"] = "query",
            ["scope"] = scope,
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["prompt"] = "select_account"
        });

        return new MicrosoftAuthorizationRequest(url, state, nonce, codeVerifier);
    }

    public async Task<MicrosoftIdentity> ExchangeCodeAndValidateAsync(
        string code,
        string redirectUri,
        string codeVerifier,
        string expectedNonce,
        CancellationToken cancellationToken = default)
    {
        var options = optionsMonitor.CurrentValue;
        if (!options.IsConfigured)
            throw new MicrosoftSsoException("not_configured", "Đăng nhập Microsoft chưa được cấu hình.");

        var tokenEndpoint = $"https://login.microsoftonline.com/{Uri.EscapeDataString(options.EffectiveAuthorityTenant)}/oauth2/v2.0/token";
        var scope = string.IsNullOrWhiteSpace(options.Scope) ? "openid profile email" : options.Scope.Trim();

        using var request = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = options.ClientId.Trim(),
                ["client_secret"] = options.ClientSecret,
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = redirectUri,
                ["code_verifier"] = codeVerifier,
                ["scope"] = scope
            })
        };

        var httpClient = httpClientFactory.CreateClient(HttpClientName);
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var payloadText = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Microsoft token exchange failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw new MicrosoftSsoException("token_exchange_failed", "Không thể xác thực mã đăng nhập với Microsoft.");
        }

        var idToken = TryReadJsonProperty(payloadText, "id_token");
        if (string.IsNullOrWhiteSpace(idToken))
            throw new MicrosoftSsoException("invalid_token", "Phản hồi từ Microsoft không chứa ID token hợp lệ.");

        var oidcConfig = await GetOidcConfigurationAsync(options, cancellationToken);
        var principal = ValidateIdToken(idToken, oidcConfig, options, expectedNonce);
        return ExtractAndValidateIdentity(principal, options);
    }

    private static MicrosoftIdentity ExtractAndValidateIdentity(ClaimsPrincipal principal, MicrosoftAuthOptions options)
    {
        var objectId = principal.FindFirst("oid")?.Value?.Trim() ?? principal.FindFirst("sub")?.Value?.Trim() ?? string.Empty;
        var tenantId = principal.FindFirst("tid")?.Value?.Trim() ?? string.Empty;
        var displayName = principal.FindFirst("name")?.Value?.Trim() ?? string.Empty;
        var rawEmail = new[]
        {
            principal.FindFirst("email")?.Value,
            principal.FindFirst("preferred_username")?.Value,
            principal.FindFirst("upn")?.Value
        }.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();

        if (string.IsNullOrWhiteSpace(rawEmail) || !TryNormalizeEmail(rawEmail, out var normalizedEmail, out var domain))
            throw new MicrosoftSsoException("missing_email", "Tài khoản Microsoft không có email hợp lệ.");

        var allowedTenants = options.GetEffectiveAllowedTenantIds();
        if (allowedTenants.Length > 0 && !allowedTenants.Contains(tenantId, StringComparer.OrdinalIgnoreCase))
            throw new MicrosoftSsoException("invalid_tenant", "Tài khoản Microsoft không thuộc tổ chức được phép.");

        var allowedDomains = options.AllowedDomains
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => d.Trim().TrimStart('@').ToLowerInvariant())
            .ToArray();
        if (allowedDomains.Length > 0 && !allowedDomains.Contains(domain, StringComparer.OrdinalIgnoreCase))
            throw new MicrosoftSsoException("invalid_domain", "Email Microsoft không thuộc tên miền ICTU được phép.");

        string? inferredCode = null;
        var atIndex = normalizedEmail.IndexOf('@');
        if (atIndex > 0) inferredCode = normalizedEmail[..atIndex].Trim().ToUpperInvariant();

        return new MicrosoftIdentity(objectId, tenantId, normalizedEmail, displayName, inferredCode);
    }

    private static ClaimsPrincipal ValidateIdToken(string idToken, OpenIdConnectConfiguration oidcConfig, MicrosoftAuthOptions options, string expectedNonce)
    {
        var authorityTenant = options.EffectiveAuthorityTenant;
        var isSingleTenant = Guid.TryParse(authorityTenant, out _);
        var allowedTenants = options.GetEffectiveAllowedTenantIds();

        var parameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = oidcConfig.SigningKeys,
            ValidateAudience = true,
            ValidAudience = options.ClientId.Trim(),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2),
            ValidateIssuer = true
        };

        if (isSingleTenant)
        {
            parameters.ValidIssuer = $"https://login.microsoftonline.com/{authorityTenant}/v2.0";
        }
        else
        {
            parameters.IssuerValidator = (issuer, securityToken, _) =>
            {
                if (securityToken is JwtSecurityToken jwt)
                {
                    var tid = jwt.Claims.FirstOrDefault(c => c.Type == "tid")?.Value?.Trim();
                    if (!string.IsNullOrWhiteSpace(tid)
                        && string.Equals(issuer, $"https://login.microsoftonline.com/{tid}/v2.0", StringComparison.OrdinalIgnoreCase)
                        && (allowedTenants.Length == 0 || allowedTenants.Contains(tid, StringComparer.OrdinalIgnoreCase)))
                    {
                        return issuer;
                    }
                }
                throw new SecurityTokenInvalidIssuerException("Token issuer does not match allowed tenant.");
            };
        }

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        ClaimsPrincipal principal;
        try
        {
            principal = handler.ValidateToken(idToken, parameters, out _);
        }
        catch (SecurityTokenInvalidIssuerException ex)
        {
            throw new MicrosoftSsoException("invalid_tenant", "Tenant Microsoft không được phép.", ex);
        }
        catch (SecurityTokenException ex)
        {
            throw new MicrosoftSsoException("invalid_token", "ID token từ Microsoft không hợp lệ.", ex);
        }

        var tokenNonce = principal.FindFirst("nonce")?.Value;
        if (string.IsNullOrWhiteSpace(tokenNonce) || string.IsNullOrWhiteSpace(expectedNonce)
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(tokenNonce), Encoding.UTF8.GetBytes(expectedNonce)))
        {
            throw new MicrosoftSsoException("invalid_token", "Mã nonce xác thực không khớp.");
        }

        return principal;
    }

    private Task<OpenIdConnectConfiguration> GetOidcConfigurationAsync(MicrosoftAuthOptions options, CancellationToken ct)
    {
        var metadataAddress = $"https://login.microsoftonline.com/{Uri.EscapeDataString(options.EffectiveAuthorityTenant)}/v2.0/.well-known/openid-configuration";
        ConfigurationManager<OpenIdConnectConfiguration> manager;
        lock (_configLock)
        {
            if (_configurationManager is null || !string.Equals(_cachedMetadataAddress, metadataAddress, StringComparison.OrdinalIgnoreCase))
            {
                var client = httpClientFactory.CreateClient(HttpClientName);
                _configurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    metadataAddress,
                    new OpenIdConnectConfigurationRetriever(),
                    new HttpDocumentRetriever(client) { RequireHttps = true });
                _cachedMetadataAddress = metadataAddress;
            }
            manager = _configurationManager;
        }
        return manager.GetConfigurationAsync(ct);
    }

    private static string CreateToken(int bytes) => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(bytes));

    private static bool TryNormalizeEmail(string raw, out string email, out string domain)
    {
        email = string.Empty;
        domain = string.Empty;
        try
        {
            var address = new MailAddress(raw);
            if (!string.Equals(address.Address, raw, StringComparison.OrdinalIgnoreCase)) return false;
            email = raw.ToLowerInvariant();
            domain = address.Host.ToLowerInvariant();
            return !string.IsNullOrWhiteSpace(domain);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string? TryReadJsonProperty(string json, string propertyName)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty(propertyName, out var prop)
                && prop.ValueKind == JsonValueKind.String)
                return prop.GetString();
        }
        catch (JsonException) { }
        return null;
    }
}

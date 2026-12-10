using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Bruktborsen.Web.Client.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Bruktborsen.Web.Auth;

public record AuthResult(bool Success, string? ErrorMessage = null)
{
    public static AuthResult Ok() => new(true);
    public static AuthResult Fail(string message) => new(false, message);
}

// Svaret fra /api/auth/login og /api/auth/refresh (MapIdentityApi)
public class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public long ExpiresIn { get; set; }
    public string RefreshToken { get; set; } = string.Empty;
}

// Innlogging, registrering og fornyelse av token mot API-et.
// Finnes bare på serveren: tokenene skal aldri til nettleseren.
public class AuthService(IHttpClientFactory httpClientFactory, ILogger<AuthService> logger)
{
    public const string ApiClientName = "BruktborsenApi";

    private const string NoConnection = "Får ikke kontakt med Bruktbørsen akkurat nå. Prøv igjen om litt.";
    private const string GenericFailure = "Innloggingen feilet. Prøv igjen om litt.";

    private HttpClient Http => httpClientFactory.CreateClient(ApiClientName);

    public async Task<AuthResult> LoginAsync(HttpContext httpContext, string email, string password)
    {
        var (tokens, error) = await RequestTokensAsync(email, password);
        return tokens is null
            ? AuthResult.Fail(error!)
            : await SignInAsync(httpContext, tokens);
    }

    public async Task<AuthResult> RegisterAsync(HttpContext httpContext, string fullName, string email, string password)
    {
        try
        {
            using var response = await Http.PostAsJsonAsync("api/auth/register", new { email, password });
            if (!response.IsSuccessStatusCode)
                return AuthResult.Fail(await ReadRegisterErrorAsync(response));
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Registrering feilet");
            return AuthResult.Fail(NoConnection);
        }

        // Logg inn, sett navnet (PUT /api/auth/me), og opprett cookien
        var (tokens, error) = await RequestTokensAsync(email, password);
        if (tokens is null) return AuthResult.Fail(error!);

        await UpdateFullNameAsync(tokens.AccessToken, fullName);
        return await SignInAsync(httpContext, tokens);
    }

    public Task LogoutAsync(HttpContext httpContext) =>
        httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

    // Kjøres av cookie-autentiseringen ved hver forespørsel.
    // Fornyer tokenet når det har mindre enn 5 minutter igjen.
    public async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null) return;

        if (!long.TryParse(principal.FindFirst(AuthClaims.ExpiresAt)?.Value, out var expiresAt))
        {
            await RejectAsync(context);
            return;
        }

        if (DateTimeOffset.UtcNow < DateTimeOffset.FromUnixTimeSeconds(expiresAt).AddMinutes(-5))
            return;

        var refreshToken = principal.FindFirst(AuthClaims.RefreshToken)?.Value;
        var tokens = string.IsNullOrEmpty(refreshToken) ? null : await RefreshTokensAsync(refreshToken);
        var newPrincipal = tokens is null ? null : await CreatePrincipalAsync(tokens);

        if (newPrincipal is null)
        {
            await RejectAsync(context);
            return;
        }

        context.ReplacePrincipal(newPrincipal);
        context.ShouldRenew = true;
    }

    // ---------- Private hjelpere ----------

    private async Task<(TokenResponse? Tokens, string? Error)> RequestTokensAsync(string email, string password)
    {
        try
        {
            using var response = await Http.PostAsJsonAsync("api/auth/login", new { email, password });

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return (null, "Feil e-post eller passord.");

            if (!response.IsSuccessStatusCode)
                return (null, GenericFailure);

            var tokens = await response.Content.ReadFromJsonAsync<TokenResponse>();
            return tokens is null ? (null, GenericFailure) : (tokens, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            logger.LogWarning(ex, "Innlogging feilet");
            return (null, NoConnection);
        }
    }

    private async Task<TokenResponse?> RefreshTokensAsync(string refreshToken)
    {
        try
        {
            using var response = await Http.PostAsJsonAsync("api/auth/refresh", new { refreshToken });
            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<TokenResponse>()
                : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            logger.LogWarning(ex, "Fornyelse av token feilet");
            return null;
        }
    }

    private async Task<AuthResult> SignInAsync(HttpContext httpContext, TokenResponse tokens)
    {
        var principal = await CreatePrincipalAsync(tokens);
        if (principal is null) return AuthResult.Fail(GenericFailure);

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });

        return AuthResult.Ok();
    }

    // Henter brukerinfo fra /api/auth/me og bygger brukeren som lagres i cookien
    private async Task<ClaimsPrincipal?> CreatePrincipalAsync(TokenResponse tokens)
    {
        UserInfoDto? user;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

            using var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode) return null;

            user = await response.Content.ReadFromJsonAsync<UserInfoDto>();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            logger.LogWarning(ex, "Kunne ikke hente brukerinfo");
            return null;
        }

        if (user is null) return null;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, string.IsNullOrWhiteSpace(user.FullName) ? user.Email : user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(AuthClaims.AccessToken, tokens.AccessToken),
            new(AuthClaims.RefreshToken, tokens.RefreshToken),
            new(AuthClaims.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(tokens.ExpiresIn).ToUnixTimeSeconds().ToString())
        };
        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    private async Task UpdateFullNameAsync(string accessToken, string fullName)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, "api/auth/me")
            {
                Content = JsonContent.Create(new { fullName })
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                logger.LogWarning("Kunne ikke sette navn: {Status}", response.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            // Ikke kritisk: brukeren vises med e-post i stedet for navn
            logger.LogWarning(ex, "Kunne ikke sette navn");
        }
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    // Identity sender feilkoder (f.eks. "PasswordRequiresDigit") som nøkler i "errors"
    private static async Task<string> ReadRegisterErrorAsync(HttpResponseMessage response)
    {
        var codes = new List<string>();
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (document.RootElement.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                codes.AddRange(errors.EnumerateObject().Select(e => e.Name));
        }
        catch (JsonException)
        {
        }

        var messages = codes.Select(TranslateIdentityError).Distinct().ToList();
        return messages.Count > 0
            ? string.Join(" ", messages)
            : "Registreringen feilet. Sjekk feltene og prøv igjen.";
    }

    private static string TranslateIdentityError(string code) => code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Det finnes allerede en bruker med denne e-postadressen.",
        "InvalidEmail" or "InvalidUserName" => "E-postadressen er ugyldig.",
        "PasswordTooShort" => "Passordet må være minst 6 tegn.",
        "PasswordRequiresDigit" => "Passordet må inneholde minst ett tall.",
        "PasswordRequiresLower" => "Passordet må inneholde minst én liten bokstav.",
        "PasswordRequiresUpper" => "Passordet må inneholde minst én stor bokstav.",
        "PasswordRequiresNonAlphanumeric" => "Passordet må inneholde minst ett spesialtegn (f.eks. ! eller #).",
        "PasswordRequiresUniqueChars" => "Passordet må ha flere ulike tegn.",
        _ => "Registreringen feilet. Sjekk feltene og prøv igjen."
    };
}
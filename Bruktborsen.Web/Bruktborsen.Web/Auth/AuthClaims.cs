using Microsoft.AspNetCore.Components.Authorization;

namespace Bruktborsen.Web.Auth;

// Egne claim-typer for tokenene fra API-et. De ligger i den krypterte cookien,
// men skal aldri sendes videre til nettleseren.
public static class AuthClaims
{
    public const string AccessToken = "bb:access_token";
    public const string RefreshToken = "bb:refresh_token";
    public const string ExpiresAt = "bb:expires_at";

    private static readonly HashSet<string> ServerOnly = [AccessToken, RefreshToken, ExpiresAt];

    // Bestemmer hva WebAssembly-delen får vite om brukeren:
    // alle claims (id, navn, e-post, roller) unntatt tokenene.
    public static ValueTask<AuthenticationStateData?> SerializeForClient(AuthenticationState state)
    {
        if (state.User.Identity?.IsAuthenticated != true)
            return ValueTask.FromResult<AuthenticationStateData?>(null);

        var data = new AuthenticationStateData();
        foreach (var claim in state.User.Claims.Where(c => !ServerOnly.Contains(c.Type)))
            data.Claims.Add(new ClaimData(claim.Type, claim.Value));

        return ValueTask.FromResult<AuthenticationStateData?>(data);
    }
}

// Hindrer at returnUrl kan sende brukeren til et annet nettsted etter innlogging
public static class ReturnUrls
{
    public static string Sanitize(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl)
        && returnUrl.StartsWith('/')
        && !returnUrl.StartsWith("//")
        && !returnUrl.StartsWith("/\\")
            ? returnUrl
            : "/";
}
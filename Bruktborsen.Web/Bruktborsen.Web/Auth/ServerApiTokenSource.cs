using System.Security.Claims;
using Bruktborsen.Web.Client.Services;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bruktborsen.Web.Auth;

// Henter tokenet til innlogget bruker når API-klienten kjører på serveren.
// AuthenticationStateProvider virker både i Static SSR og i InteractiveServer-kretser
// (der HttpContext ikke er tilgjengelig). HttpContext brukes bare som reserve.
public class ServerApiTokenSource(
    AuthenticationStateProvider authenticationStateProvider,
    IHttpContextAccessor httpContextAccessor) : IApiTokenSource
{
    public async Task<string?> GetAccessTokenAsync()
    {
        ClaimsPrincipal? user;
        try
        {
            user = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;
        }
        catch (InvalidOperationException)
        {
            // Kalt utenfor en Razor-komponent
            user = httpContextAccessor.HttpContext?.User;
        }

        return user?.FindFirst(AuthClaims.AccessToken)?.Value;
    }
}
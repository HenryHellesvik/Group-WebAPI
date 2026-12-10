namespace Bruktborsen.Web.Client.Services;

// Hvor API-klienten henter tokenet fra. Serveren har sin egen implementasjon
// (ServerApiTokenSource) som leser tokenet fra den innloggede brukeren.
public interface IApiTokenSource
{
    Task<string?> GetAccessTokenAsync();
}

// I nettleseren har vi aldri tokenet. Kallene går via /bff/ på serveren, og serveren legger på tokenet fra cookien.
public class BrowserApiTokenSource : IApiTokenSource
{
    public Task<string?> GetAccessTokenAsync() => Task.FromResult<string?>(null);
}
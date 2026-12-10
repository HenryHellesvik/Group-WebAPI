namespace Bruktborsen.Web.Client.Services;

// Resultatet av et kall mot API-et. Komponentene sjekker Success og viser ErrorMessage ved feil
public class ApiResult
{
    public bool Success { get; init; }
    
    public int StatusCode { get; init; }
    
    public string? ErrorMessage { get; init; }
    
    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; init; } =
        new Dictionary<string, string[]>();

    public bool IsNotFound => StatusCode == 404;
    public bool IsUnauthorized => StatusCode == 401;
    public bool IsForbidden => StatusCode == 403;
    public bool IsConflict => StatusCode == 409;

    public static ApiResult Ok(int statusCode = 200) =>
        new() { Success = true, StatusCode = statusCode };
}

public class ApiResult<T> : ApiResult
{
    public T? Data { get; init; }

    public static ApiResult<T> WithData(T? data, int statusCode = 200) =>
        new() { Success = true, StatusCode = statusCode, Data = data };
    
    public static ApiResult<T> FromError(ApiResult error) => new()
    {
        Success = false,
        StatusCode = error.StatusCode,
        ErrorMessage = error.ErrorMessage,
        ValidationErrors = error.ValidationErrors
    };
}
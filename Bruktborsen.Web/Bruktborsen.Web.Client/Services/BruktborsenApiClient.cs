using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bruktborsen.Web.Client.Models;
using Microsoft.Extensions.Logging;

namespace Bruktborsen.Web.Client.Services;

// JSON-oppsett som matcher API-et: camelCase og enums som tekst
public static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}

// Implementasjonen av IBruktborsenApi. All HTTP, JSON og feiloversettelse skjer her,
// så komponentene bare trenger å forholde seg til ApiResult.
// Stiene er relative (uten "/" først) slik at de legges til HttpClient.BaseAddress.
public class BruktborsenApiClient(
    HttpClient http,
    IApiTokenSource tokenSource,
    ILogger<BruktborsenApiClient> logger) : IBruktborsenApi
{
    // ---------- Annonser ----------

    public Task<ApiResult<List<ListingDto>>> SearchListingsAsync(ListingQuery query) =>
        GetAsync<List<ListingDto>>("api/listings" + query.ToQueryString());

    public Task<ApiResult<ListingDetailsDto>> GetListingAsync(int id) =>
        GetAsync<ListingDetailsDto>($"api/listings/{id}");

    public Task<ApiResult<List<ListingDto>>> GetMyListingsAsync() =>
        GetAsync<List<ListingDto>>("api/listings/my");

    public Task<ApiResult<ListingDetailsDto>> CreateListingAsync(ListingRequest request) =>
        PostAsync<ListingDetailsDto>("api/listings", request);

    public Task<ApiResult<ListingDetailsDto>> UpdateListingAsync(int id, ListingRequest request) =>
        PutAsync<ListingDetailsDto>($"api/listings/{id}", request);

    public Task<ApiResult> RemoveListingAsync(int id) =>
        DeleteAsync($"api/listings/{id}");

    // ---------- Kategorier ----------

    public Task<ApiResult<List<CategoryDto>>> GetCategoriesAsync() =>
        GetAsync<List<CategoryDto>>("api/categories");

    public Task<ApiResult<CategoryDto>> CreateCategoryAsync(CategoryRequest request) =>
        PostAsync<CategoryDto>("api/categories", request);

    public Task<ApiResult<CategoryDto>> UpdateCategoryAsync(int id, CategoryRequest request) =>
        PutAsync<CategoryDto>($"api/categories/{id}", request);

    public Task<ApiResult> DeleteCategoryAsync(int id) =>
        DeleteAsync($"api/categories/{id}");

    // ---------- Bud ----------

    public Task<ApiResult<List<OfferDto>>> GetOffersForListingAsync(int listingId) =>
        GetAsync<List<OfferDto>>($"api/listings/{listingId}/offers");

    public Task<ApiResult<List<OfferDto>>> GetMyOffersAsync() =>
        GetAsync<List<OfferDto>>("api/offers/my");

    public Task<ApiResult<OfferDto>> CreateOfferAsync(int listingId, int amount) =>
        PostAsync<OfferDto>($"api/listings/{listingId}/offers", new { amount });

    public Task<ApiResult<OfferDto>> AcceptOfferAsync(int offerId) =>
        PostAsync<OfferDto>($"api/offers/{offerId}/accept");

    public Task<ApiResult<OfferDto>> RejectOfferAsync(int offerId) =>
        PostAsync<OfferDto>($"api/offers/{offerId}/reject");

    public Task<ApiResult<OfferDto>> WithdrawOfferAsync(int offerId) =>
        PostAsync<OfferDto>($"api/offers/{offerId}/withdraw");

    // ---------- Favoritter ----------

    public Task<ApiResult<List<FavoriteDto>>> GetFavoritesAsync() =>
        GetAsync<List<FavoriteDto>>("api/favorites");

    public Task<ApiResult<FavoriteDto>> AddFavoriteAsync(int listingId) =>
        PostAsync<FavoriteDto>($"api/favorites/{listingId}");

    public Task<ApiResult> RemoveFavoriteAsync(int listingId) =>
        DeleteAsync($"api/favorites/{listingId}");

    // ---------- Analyse ----------

    public Task<ApiResult<PriceSuggestionDto>> GetPriceSuggestionAsync(int categoryId, Condition condition) =>
        GetAsync<PriceSuggestionDto>($"api/analytics/price-suggestion?categoryId={categoryId}&condition={condition}");

    public Task<ApiResult<CategoryStatsDto>> GetCategoryStatsAsync(int categoryId) =>
        GetAsync<CategoryStatsDto>($"api/analytics/categories/{categoryId}/stats");

    public Task<ApiResult<List<CategoryStatsDto>>> GetMarketOverviewAsync() =>
        GetAsync<List<CategoryStatsDto>>("api/analytics/overview");

    public Task<ApiResult<PriceHistoryDto>> GetPriceHistoryAsync(int listingId) =>
        GetAsync<PriceHistoryDto>($"api/analytics/listings/{listingId}/price-history");

    // ---------- Bruker ----------

    public Task<ApiResult<UserInfoDto>> GetCurrentUserAsync() =>
        GetAsync<UserInfoDto>("api/auth/me");

    // ---------- Hjelpemetoder ----------

    private Task<ApiResult<T>> GetAsync<T>(string url) => SendAsync<T>(HttpMethod.Get, url);

    private Task<ApiResult<T>> PostAsync<T>(string url, object? body = null) => SendAsync<T>(HttpMethod.Post, url, body);

    private Task<ApiResult<T>> PutAsync<T>(string url, object body) => SendAsync<T>(HttpMethod.Put, url, body);

    // Bygger forespørselen og legger på token hvis vi har et (bare på serveren)
    private async Task<HttpResponseMessage> SendRequestAsync(HttpMethod method, string url, object? body)
    {
        using var request = new HttpRequestMessage(method, url);

        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: ApiJson.Options);

        var token = await tokenSource.GetAccessTokenAsync();
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await http.SendAsync(request);
    }
    
    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        try
        {
            using var response = await SendRequestAsync(method, url, body);

            if (!response.IsSuccessStatusCode)
                return ApiResult<T>.FromError(await ReadErrorAsync(response));

            if (response.StatusCode == HttpStatusCode.NoContent)
                return ApiResult<T>.WithData(default, 204);

            var data = await response.Content.ReadFromJsonAsync<T>(ApiJson.Options);
            return ApiResult<T>.WithData(data, (int)response.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            return ApiResult<T>.FromError(HandleException(ex));
        }
    }
    
    private async Task<ApiResult> DeleteAsync(string url)
    {
        try
        {
            using var response = await SendRequestAsync(HttpMethod.Delete, url, null);

            return response.IsSuccessStatusCode
                ? ApiResult.Ok((int)response.StatusCode)
                : await ReadErrorAsync(response);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return HandleException(ex);
        }
    }
    
    private static async Task<ApiResult> ReadErrorAsync(HttpResponseMessage response)
    {
        var status = (int)response.StatusCode;
        string? detail = null;
        var validationErrors = new Dictionary<string, string[]>();

        try
        {
            var body = await response.Content.ReadAsStringAsync();
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;

                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
                        detail = d.GetString();

                    if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var field in errors.EnumerateObject())
                        {
                            if (field.Value.ValueKind != JsonValueKind.Array) continue;

                            validationErrors[field.Name] = field.Value.EnumerateArray()
                                .Where(e => e.ValueKind == JsonValueKind.String)
                                .Select(e => e.GetString()!)
                                .ToArray();
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Svaret var ikke JSON. Da brukes standardmeldingen under.
        }

        var message =
            !string.IsNullOrWhiteSpace(detail) ? detail
            : validationErrors.Count > 0 ? string.Join(" ", validationErrors.Values.SelectMany(v => v).Distinct())
            : DefaultMessage(status);

        return new ApiResult
        {
            Success = false,
            StatusCode = status,
            ErrorMessage = message,
            ValidationErrors = validationErrors
        };
    }

    // Brukes når API-et ikke har sendt med noen forklaring (f.eks. tom 401/403)
    private static string DefaultMessage(int status) => status switch
    {
        400 => "Noe i forespørselen var ugyldig. Sjekk feltene og prøv igjen.",
        401 => "Du må logge inn for å gjøre dette.",
        403 => "Du har ikke tilgang til å gjøre dette.",
        404 => "Vi fant ikke det du lette etter. Det kan ha blitt fjernet.",
        409 => "Handlingen kunne ikke gjennomføres fordi noe er endret. Last siden på nytt og prøv igjen.",
        502 => "Får ikke kontakt med Bruktbørsen akkurat nå. Prøv igjen om litt.",
        >= 500 => "Det oppstod en feil hos Bruktbørsen. Prøv igjen om litt.",
        _ => $"Noe gikk galt (feilkode {status})."
    };

    private ApiResult HandleException(Exception ex)
    {
        logger.LogWarning(ex, "Kall mot API-et feilet");

        var message = ex switch
        {
            HttpRequestException => "Får ikke kontakt med Bruktbørsen akkurat nå. Prøv igjen om litt.",
            TaskCanceledException => "Det tok for lang tid å få svar. Prøv igjen.",
            _ => "Fikk et uventet svar fra serveren."
        };

        return new ApiResult { Success = false, StatusCode = 0, ErrorMessage = message };
    }
}
using Bruktborsen.Web.Client.Models;

namespace Bruktborsen.Web.Client.Services;

// Én felles inngang til API-et for alle komponenter.
public interface IBruktborsenApi
{
    // Annonser
    Task<ApiResult<List<ListingDto>>> SearchListingsAsync(ListingQuery query);
    Task<ApiResult<ListingDetailsDto>> GetListingAsync(int id);
    Task<ApiResult<List<ListingDto>>> GetMyListingsAsync();
    Task<ApiResult<ListingDetailsDto>> CreateListingAsync(ListingRequest request);
    Task<ApiResult<ListingDetailsDto>> UpdateListingAsync(int id, ListingRequest request);
    Task<ApiResult> RemoveListingAsync(int id);

    // Kategorier
    Task<ApiResult<List<CategoryDto>>> GetCategoriesAsync();
    Task<ApiResult<CategoryDto>> CreateCategoryAsync(CategoryRequest request);
    Task<ApiResult<CategoryDto>> UpdateCategoryAsync(int id, CategoryRequest request);
    Task<ApiResult> DeleteCategoryAsync(int id);

    // Bud
    Task<ApiResult<List<OfferDto>>> GetOffersForListingAsync(int listingId);
    Task<ApiResult<List<OfferDto>>> GetMyOffersAsync();
    Task<ApiResult<OfferDto>> CreateOfferAsync(int listingId, int amount);
    Task<ApiResult<OfferDto>> AcceptOfferAsync(int offerId);
    Task<ApiResult<OfferDto>> RejectOfferAsync(int offerId);
    Task<ApiResult<OfferDto>> WithdrawOfferAsync(int offerId);

    // Favoritter
    Task<ApiResult<List<FavoriteDto>>> GetFavoritesAsync();
    Task<ApiResult<FavoriteDto>> AddFavoriteAsync(int listingId);
    Task<ApiResult> RemoveFavoriteAsync(int listingId);

    // Analyse
    Task<ApiResult<PriceSuggestionDto>> GetPriceSuggestionAsync(int categoryId, Condition condition);
    Task<ApiResult<CategoryStatsDto>> GetCategoryStatsAsync(int categoryId);
    Task<ApiResult<List<CategoryStatsDto>>> GetMarketOverviewAsync();
    Task<ApiResult<PriceHistoryDto>> GetPriceHistoryAsync(int listingId);

    // Innlogget bruker
    Task<ApiResult<UserInfoDto>> GetCurrentUserAsync();
}
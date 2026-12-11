using System.ComponentModel.DataAnnotations;

namespace Bruktborsen.Web.Client.Models;

// Brukes i lister: søk, mine annonser
public class ListingDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int Price { get; set; }
    public Condition Condition { get; set; }
    public ListingStatus Status { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime CreatedDate { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
}

// GET /api/listings/{id}
public class ListingDetailsDto : ListingDto
{
    public string? Description { get; set; }
    public DateTime? SoldDate { get; set; }
    public int? SoldPrice { get; set; }
    public string SellerId { get; set; } = string.Empty;
    public string SellerName { get; set; } = string.Empty;
    public int OfferCount { get; set; }
    public PriceAssessment PriceAssessment { get; set; }
}

// Skjemamodell for opprett/endre annonse (POST/PUT /api/listings).
public class ListingRequest
{
    [Required(ErrorMessage = "Tittel er påkrevd")]
    [MaxLength(100, ErrorMessage = "Tittelen kan maks være 100 tegn")]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000, ErrorMessage = "Beskrivelsen kan maks være 2000 tegn")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Pris er påkrevd")]
    [Range(1, int.MaxValue, ErrorMessage = "Prisen må være større enn 0")]
    public int? Price { get; set; }

    public Condition Condition { get; set; } = Condition.Good;

    [MaxLength(500, ErrorMessage = "Bildeadressen er for lang")]
    [Url(ErrorMessage = "Bildeadressen må være en gyldig URL (https://…)")]
    public string? ImageUrl
    {
        get => imageUrl;
        set => imageUrl = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
    private string? imageUrl;

    [Required(ErrorMessage = "Velg en kategori")]
    [Range(1, int.MaxValue, ErrorMessage = "Velg en kategori")]
    public int? CategoryId { get; set; }

    // Fyller ut skjemaet når en eksisterende annonse skal endres
    public static ListingRequest FromListing(ListingDetailsDto listing) => new()
    {
        Title = listing.Title,
        Description = listing.Description,
        Price = listing.Price,
        Condition = listing.Condition,
        ImageUrl = listing.ImageUrl,
        CategoryId = listing.CategoryId
    };
}

// Filtre for GET /api/listings. Tomme verdier tas ikke med i URL-en.
public class ListingQuery
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public Condition? Condition { get; set; }
    public int? MinPrice { get; set; }
    public int? MaxPrice { get; set; }
    public string? Sort { get; set; }

    public string ToQueryString()
    {
        var parts = new List<string>();

        void Add(string key, object? value)
        {
            var text = value?.ToString()?.Trim();
            if (!string.IsNullOrEmpty(text))
                parts.Add($"{key}={Uri.EscapeDataString(text)}");
        }

        Add("search", Search);
        Add("categoryId", CategoryId);
        Add("condition", Condition);
        Add("minPrice", MinPrice);
        Add("maxPrice", MaxPrice);
        Add("sort", Sort);

        return parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts);
    }
}

// Gyldige verdier for sortering i API-et
public static class ListingSort
{
    public const string Newest = "newest";
    public const string PriceAsc = "price_asc";
    public const string PriceDesc = "price_desc";
}
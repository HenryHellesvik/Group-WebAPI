using System.ComponentModel.DataAnnotations;

namespace Bruktborsen.Web.Client.Models;

public class OfferDto
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string ListingTitle { get; set; } = string.Empty;
    public string BuyerId { get; set; } = string.Empty;
    public string BuyerName { get; set; } = string.Empty;
    public int Amount { get; set; }
    public OfferStatus Status { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class CreateOfferRequest
{
    [Required(ErrorMessage = "Skriv inn et beløp")]
    [Range(1, int.MaxValue, ErrorMessage = "Budet må være større enn 0")]
    public int? Amount { get; set; }
}
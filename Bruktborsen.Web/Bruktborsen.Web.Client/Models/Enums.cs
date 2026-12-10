namespace Bruktborsen.Web.Client.Models;

public enum Condition
{
    New,
    LikeNew,
    Good,
    Used,
    Defect
}

public enum ListingStatus
{
    Active,
    Sold,
    Removed
}

public enum OfferStatus
{
    Pending,
    Accepted,
    Rejected,
    Withdrawn
}

public enum PriceAssessment
{
    Low,
    Normal,
    High,
    Unknown
}
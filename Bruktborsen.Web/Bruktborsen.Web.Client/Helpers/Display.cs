using System.Globalization;
using Bruktborsen.Web.Client.Models;

namespace Bruktborsen.Web.Client.Helpers;

// Formaterer verdier fra API-et for visning på norsk
public static class Display
{
    private static readonly string[] MonthNames =
        ["jan.", "feb.", "mars", "apr.", "mai", "juni", "juli", "aug.", "sep.", "okt.", "nov.", "des."];

    private static readonly TimeZoneInfo NorwegianTime = FindNorwegianTimeZone();

    // ---------- Enums ----------

    public static string Label(Condition condition) => condition switch
    {
        Condition.New => "Forseglet",
        Condition.LikeNew => "Komplett i eske",
        Condition.Good => "Med eske",
        Condition.Used => "Kun spillet",
        Condition.Defect => "Defekt",
        _ => condition.ToString()
    };

    public static string Label(ListingStatus status) => status switch
    {
        ListingStatus.Active => "Til salgs",
        ListingStatus.Sold => "Solgt",
        ListingStatus.Removed => "Fjernet",
        _ => status.ToString()
    };

    public static string Label(OfferStatus status) => status switch
    {
        OfferStatus.Pending => "Venter på svar",
        OfferStatus.Accepted => "Akseptert",
        OfferStatus.Rejected => "Avslått",
        OfferStatus.Withdrawn => "Trukket",
        _ => status.ToString()
    };

    // Til nedtrekkslister, i rekkefølge fra best til dårligst
    public static IReadOnlyList<Condition> AllConditions { get; } = Enum.GetValues<Condition>();

    // ---------- Pris ----------

    // 12500 -> "12 500 kr" (hardt mellomrom så beløpet ikke brytes over to linjer)
    public static string Price(int amount) =>
        amount.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", "\u00A0") + "\u00A0kr";

    public static string Price(double? amount) =>
        amount.HasValue ? Price((int)Math.Round(amount.Value)) : "–";

    public static string Percent(double? value, int decimals = 0) =>
        value.HasValue
            ? Math.Round(value.Value, decimals)
                  .ToString(decimals == 0 ? "0" : "0." + new string('#', decimals), CultureInfo.InvariantCulture)
                  .Replace('.', ',') + "\u00A0%"
            : "–";

    // ---------- Dato og tid ----------

    // API-et sender UTC-tider. Vi viser dem i norsk tid.
    public static DateTime ToNorwegianTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), NorwegianTime);

    // "8. des. 2026"
    public static string Date(DateTime utc)
    {
        var local = ToNorwegianTime(utc);
        return $"{local.Day}. {MonthNames[local.Month - 1]} {local.Year}";
    }

    // "8. des. 2026 kl. 14:05"
    public static string DateAndTime(DateTime utc)
    {
        var local = ToNorwegianTime(utc);
        return $"{Date(utc)} kl. {local:HH\\:mm}";
    }

    // "for 3 timer siden", "i går", eller dato for eldre ting
    public static string TimeAgo(DateTime utc)
    {
        var elapsed = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);

        if (elapsed.TotalMinutes < 1) return "akkurat nå";
        if (elapsed.TotalMinutes < 60) return $"for {(int)elapsed.TotalMinutes} min siden";
        if (elapsed.TotalHours < 24)
        {
            var hours = (int)elapsed.TotalHours;
            return hours == 1 ? "for 1 time siden" : $"for {hours} timer siden";
        }
        if (elapsed.TotalDays < 2) return "i går";
        if (elapsed.TotalDays < 7) return $"for {(int)elapsed.TotalDays} dager siden";

        return Date(utc);
    }

    private static TimeZoneInfo FindNorwegianTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }
}
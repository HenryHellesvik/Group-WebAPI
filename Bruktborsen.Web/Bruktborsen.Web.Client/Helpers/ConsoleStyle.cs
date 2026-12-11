namespace Bruktborsen.Web.Client.Helpers;

// Kobler en kategori (konsoll) til en CSS-klasse med konsollens farge.
// Kategorier som Admin legger til senere, får en nøytral farge.
public static class ConsoleStyle
{
    public static string CssClass(string? categoryName) =>
        (categoryName ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "game boy" => "console-gb",
            "gamecube" => "console-gc",
            "nintendo ds" => "console-ds",
            "nintendo 3ds" => "console-3ds",
            "wii" => "console-wii",
            _ => "console-other"
        };
}
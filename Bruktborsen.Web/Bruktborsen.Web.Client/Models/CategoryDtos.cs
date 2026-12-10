using System.ComponentModel.DataAnnotations;

namespace Bruktborsen.Web.Client.Models;

// ---------- Kategorier ----------

public class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class CategoryRequest
{
    [Required(ErrorMessage = "Navn er påkrevd")]
    [MaxLength(50, ErrorMessage = "Navnet kan maks være 50 tegn")]
    public string Name { get; set; } = string.Empty;
}
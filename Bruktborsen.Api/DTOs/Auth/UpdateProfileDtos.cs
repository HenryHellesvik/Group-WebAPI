using System.ComponentModel.DataAnnotations;

namespace Bruktborsen.Api.DTOs.Auth;

// PUT /api/auth/me
public class UpdateProfileDto
{
    [Required(ErrorMessage = "Navn er påkrevd")]
    [MaxLength(100, ErrorMessage = "Navn kan maks være 100 tegn")]
    public string FullName { get; set; } = string.Empty;
}
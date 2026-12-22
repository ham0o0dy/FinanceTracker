using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.BusinessLogic.DTOs.Auth;

public class RegisterRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = null!;

    [Required, MinLength(1), MaxLength(100)]
    public string Name { get; set; } = null!;

    // R14 (upper, lower, digit) is enforced by the Identity password options in Program.cs.
    [Required, MinLength(8), MaxLength(100)]
    public string Password { get; set; } = null!;
}

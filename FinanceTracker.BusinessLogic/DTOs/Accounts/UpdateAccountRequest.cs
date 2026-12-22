using System.ComponentModel.DataAnnotations;
using FinanceTracker.BusinessLogic.Validation;

namespace FinanceTracker.BusinessLogic.DTOs.Accounts;

public class UpdateAccountRequest
{
    [Required, MinLength(1), MaxLength(100)]
    public string Name { get; set; } = null!;

    [Required, RegularExpression("^[A-Z]{3}$")]
    public string Currency { get; set; } = null!;

    // decimal? so that [Required] can detect a missing value.
    [Required, TwoDecimalPlaces]
    public decimal? StartAmount { get; set; }
}

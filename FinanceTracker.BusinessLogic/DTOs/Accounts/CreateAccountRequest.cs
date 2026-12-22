using System.ComponentModel.DataAnnotations;
using FinanceTracker.BusinessLogic.Validation;

namespace FinanceTracker.BusinessLogic.DTOs.Accounts;

public class CreateAccountRequest
{
    [Required, MinLength(1), MaxLength(100)]
    public string Name { get; set; } = null!;

    [Required, RegularExpression("^[A-Z]{3}$")]
    public string Currency { get; set; } = null!;

    // Optional in swagger.json (defaults to 0), at most two decimal places.
    [TwoDecimalPlaces]
    public decimal StartAmount { get; set; }
}

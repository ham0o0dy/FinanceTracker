using System.ComponentModel.DataAnnotations;
using FinanceTracker.BusinessLogic.Validation;

namespace FinanceTracker.BusinessLogic.DTOs.Operations;

// Nullable types + [Required] make a missing field a 400 validation error
// (a plain Guid or DateOnly would silently become an empty value).
public class CreateOperationRequest
{
    [Required]
    public Guid? AccountId { get; set; }

    [Required]
    public Guid? CategoryId { get; set; }

    [Required, RegularExpression("^(Income|Expense)$")]
    public string Type { get; set; } = null!;

    [Required, Range(0.01, double.MaxValue), TwoDecimalPlaces]
    public decimal? Amount { get; set; }

    [Required]
    public DateOnly? Date { get; set; }

    [MaxLength(500)]
    public string? Comment { get; set; }
}

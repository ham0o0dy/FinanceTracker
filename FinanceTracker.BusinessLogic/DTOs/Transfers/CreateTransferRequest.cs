using System.ComponentModel.DataAnnotations;
using FinanceTracker.BusinessLogic.Validation;

namespace FinanceTracker.BusinessLogic.DTOs.Transfers;

public class CreateTransferRequest
{
    [Required]
    public Guid? FromAccountId { get; set; }

    [Required]
    public Guid? ToAccountId { get; set; }

    [Required, Range(0.01, double.MaxValue), TwoDecimalPlaces]
    public decimal? Amount { get; set; }

    [Required]
    public DateOnly? Date { get; set; }

    [MaxLength(500)]
    public string? Comment { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.BusinessLogic.DTOs.Operations;

// Query string of GET /api/operations. Invalid values give a 400 automatically.
public class OperationQueryParameters
{
    public Guid? AccountId { get; set; }

    [RegularExpression("^(Income|Expense)$")]
    public string? Type { get; set; }

    // ?categoryIds=<id>&categoryIds=<id>
    public List<Guid>? CategoryIds { get; set; }

    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    [RegularExpression("^(dateDesc|dateAsc|amountDesc|amountAsc)$")]
    public string SortBy { get; set; } = "dateDesc";

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

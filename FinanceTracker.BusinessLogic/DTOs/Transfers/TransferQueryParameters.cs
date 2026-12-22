using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.BusinessLogic.DTOs.Transfers;

// Query string of GET /api/transfers. Invalid values give a 400 automatically.
public class TransferQueryParameters
{
    // Transfers where this account is the source or the destination.
    public Guid? AccountId { get; set; }

    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.BusinessLogic.DTOs.Accounts;

public class ArchiveAccountRequest
{
    // bool? so that an empty body is rejected instead of silently meaning "false".
    [Required]
    public bool? IsArchived { get; set; }
}

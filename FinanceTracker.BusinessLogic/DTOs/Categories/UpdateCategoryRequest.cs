using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.BusinessLogic.DTOs.Categories;

public class UpdateCategoryRequest
{
    [Required, MinLength(1), MaxLength(50)]
    public string Name { get; set; } = null!;
}

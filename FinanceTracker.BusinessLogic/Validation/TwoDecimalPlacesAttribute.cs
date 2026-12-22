using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.BusinessLogic.Validation;

// Money values may have at most two fraction digits (rule R2 and the "multipleOf 0.01" in swagger.json).
[AttributeUsage(AttributeTargets.Property)]
public class TwoDecimalPlacesAttribute : ValidationAttribute
{
    public TwoDecimalPlacesAttribute() : base("The value can have at most 2 decimal places.") { }

    public override bool IsValid(object? value)
    {
        if (value is null) return true; // [Required] decides if null is allowed
        if (value is decimal amount) return decimal.Round(amount, 2) == amount;
        return true;
    }
}

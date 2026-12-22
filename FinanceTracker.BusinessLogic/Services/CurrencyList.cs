using Microsoft.Extensions.Configuration;

namespace FinanceTracker.BusinessLogic.Services;

// The accepted currency codes come from configuration (Currencies:Allowed).
// If the setting is missing, the default set from the assignment is used.
public static class CurrencyList
{
    private static readonly string[] Default = { "RUB", "USD", "EUR", "CNY", "KZT", "GBP" };

    public static string[] Allowed(IConfiguration configuration)
    {
        var configured = configuration.GetSection("Currencies:Allowed")
            .GetChildren()
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .ToArray();

        return configured.Length > 0 ? configured : Default;
    }
}

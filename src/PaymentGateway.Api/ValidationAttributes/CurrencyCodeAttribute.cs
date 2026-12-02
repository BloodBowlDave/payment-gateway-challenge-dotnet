using System.ComponentModel.DataAnnotations;

namespace PaymentGateway.Api.ValidationAttributes;

/// <summary>
/// Validates that a string is one of the supported ISO 4217 currency codes.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class CurrencyCodeAttribute : ValidationAttribute
{
    private static readonly string[] SupportedCurrencies = ["GBP", "USD", "EUR"];

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
            return ValidationResult.Success;

        if (value is not string s || !SupportedCurrencies.Contains(s, StringComparer.Ordinal))
        {
            return new ValidationResult(
                ErrorMessage ?? $"{validationContext.DisplayName} must be one of: {string.Join(", ", SupportedCurrencies)}.",
                [validationContext.MemberName!]);
        }

        return ValidationResult.Success;
    }
}
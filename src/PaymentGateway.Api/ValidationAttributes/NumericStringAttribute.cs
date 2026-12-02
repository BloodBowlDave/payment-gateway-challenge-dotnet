using System.ComponentModel.DataAnnotations;

namespace PaymentGateway.Api.ValidationAttributes;

/// <summary>
/// Validates that a string contains only ASCII digits (0-9) and is between
/// <see cref="MinLength"/> and <see cref="MaxLength"/> characters long.
/// Used for card numbers (14-19) and CVVs (3-4).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NumericStringAttribute(int minLength, int maxLength) : ValidationAttribute
{
    private int MinLength { get; } = minLength;
    private int MaxLength { get; } = maxLength;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        // Null is left to [Required]
        if (value is null)
            return ValidationResult.Success;

        if (value is not string s
            || s.Length < MinLength
            || s.Length > MaxLength
            || !s.All(c => c is >= '0' and <= '9'))
        {
            return new ValidationResult(
                ErrorMessage ?? $"{validationContext.DisplayName} must be {MinLength}-{MaxLength} digits.",
                [validationContext.MemberName!]);
        }

        return ValidationResult.Success;
    }
}
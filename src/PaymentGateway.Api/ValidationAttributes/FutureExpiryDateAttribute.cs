using System.ComponentModel.DataAnnotations;

namespace PaymentGateway.Api.ValidationAttributes;

/// <summary>
/// Put on the expiry year property. Validates that the year, combined with the
/// named month property, is not in the past. A card is valid until the end of
/// its expiry month, so the current month counts as valid.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class FutureExpiryDateAttribute(string monthPropertyName) : ValidationAttribute
{
    private string MonthPropertyName { get; } = monthPropertyName;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var monthProperty = validationContext.ObjectType.GetProperty(MonthPropertyName)
                            ?? throw new InvalidOperationException($"Property '{MonthPropertyName}' not found.");

        var month = monthProperty.GetValue(validationContext.ObjectInstance) as int?;

        // Missing values or an out-of-range month are reported by [Required] / [Range]
        if (value is not int year || month is null or < 1 or > 12)
            return ValidationResult.Success;

        // Resolve TimeProvider from DI if registered, so tests can fix the clock
        var timeProvider = validationContext.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System;
        var now = timeProvider.GetUtcNow();

        var expired = (int?) year < now.Year || ((int?) year == now.Year && month < now.Month);

        return expired
            ? new ValidationResult(
                ErrorMessage ?? "The expiry date must be in the future.",
                [validationContext.MemberName!])
            : ValidationResult.Success;
    }
}
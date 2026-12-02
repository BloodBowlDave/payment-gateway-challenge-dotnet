using System.ComponentModel.DataAnnotations;

using PaymentGateway.Api.ValidationAttributes;
// ReSharper disable PropertyCanBeMadeInitOnly.Global

namespace PaymentGateway.Api.Models.Requests;

public class PostPaymentRequest
{
    [Required]
    [NumericString(14, 19)]
    public string? CardNumber { get; set; }

    [Required]
    [Range(1, 12)]
    public int? ExpiryMonth { get; set; }

    [Required]
    [FutureExpiryDate(nameof(ExpiryMonth))]
    public int? ExpiryYear { get; set; }

    [Required]
    [CurrencyCode]
    public string? Currency { get; set; }

    [Required]
    [Range(1, int.MaxValue)] // minor units, e.g. 1050 = 10.50
    public int? Amount { get; set; }

    [Required]
    [NumericString(3, 4)]
    public string? Cvv { get; set; }
}
using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.BankClient;
using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests;

/// <summary>
/// Runs the gateway with a <see cref="FakeBankClient"/>, so no bank simulator is needed.
/// </summary>
public class PaymentsControllerTests
{
    private readonly Random _random = new();

    private static HttpClient CreateClient(FakeBankClient bankClient, PaymentsRepository? paymentsRepository = null) =>
        new WebApplicationFactory<PaymentsController>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.AddSingleton<IBankClient>(bankClient);
                if (paymentsRepository is not null)
                    services.AddSingleton(paymentsRepository);
            }))
            .CreateClient();

    [Fact]
    public async Task RetrievesAPaymentSuccessfully()
    {
        // Arrange
        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Authorized,
            ExpiryYear = _random.Next(2023, 2030),
            ExpiryMonth = _random.Next(1, 12),
            Amount = _random.Next(1, 10000),
            CardNumberLastFour = _random.Next(1111, 9999).ToString(),
            Currency = "GBP"
        };

        var paymentsRepository = new PaymentsRepository();
        paymentsRepository.Add(payment);

        var client = CreateClient(new FakeBankClient(), paymentsRepository);

        // Act
        var response = await client.GetAsync($"/api/Payments/{payment.Id}");
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>(PaymentJson.Options);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await PaymentJson.AssertStatusSentAsString(response, "Authorized");
        Assert.NotNull(paymentResponse);
    }

    [Fact]
    public async Task Returns404IfPaymentNotFound()
    {
        // Arrange
        var client = CreateClient(new FakeBankClient());
        
        // Act
        var response = await client.GetAsync($"/api/Payments/{Guid.NewGuid()}");
        
        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
    
    public static TheoryData<string, object?, string> InvalidFieldCases => new()
    {
        // Required
        { "CardNumber", null,                    "The CardNumber field is required." },
        { "ExpiryMonth", null,                   "The ExpiryMonth field is required." },
        { "ExpiryYear", null,                    "The ExpiryYear field is required." },
        { "Currency", null,                      "The Currency field is required." },
        { "Amount", null,                        "The Amount field is required." },
        { "Cvv", null,                           "The Cvv field is required." },

        // Format / range
        { "CardNumber", "1234",                  "CardNumber must be 14-19 digits." },
        { "CardNumber", "22224053432488771234",  "CardNumber must be 14-19 digits." },
        { "CardNumber", "2222abcd43248877",      "CardNumber must be 14-19 digits." },
        { "ExpiryMonth", 0,                      "The field ExpiryMonth must be between 1 and 12." },
        { "ExpiryMonth", 13,                     "The field ExpiryMonth must be between 1 and 12." },
        { "ExpiryYear", 2020,                    "The expiry date must be in the future." },
        { "Currency", "JPY",                     "Currency must be one of: GBP, USD, EUR." },
        { "Currency", "gbp",                     "Currency must be one of: GBP, USD, EUR." },
        { "Amount", 0,                           "The field Amount must be between 1 and 2147483647." },
        { "Cvv", "12",                           "Cvv must be 3-4 digits." },
        { "Cvv", "12345",                        "Cvv must be 3-4 digits." },
        { "Cvv", "12a",                          "Cvv must be 3-4 digits." },
    };

    [Theory]
    [MemberData(nameof(InvalidFieldCases))]
    public async Task PostPayment_InvalidField_ReturnsBadRequest(string field, object? invalidValue, string expectedError)
    {
        // Arrange
        var bankClient = new FakeBankClient();
        var client = CreateClient(bankClient);

        // Start from a valid request and break one field
        var request = new Dictionary<string, object?>
        {
            ["CardNumber"] = "2222405343248877",
            ["ExpiryMonth"] = 4,
            ["ExpiryYear"] = DateTime.UtcNow.Year + 1,
            ["Currency"] = "GBP",
            ["Amount"] = 100,
            ["Cvv"] = "123",
        };
        request[field] = invalidValue;

        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problemDetails = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(400, problemDetails!.Status);
        var error = Assert.Single(problemDetails.Errors);   // only the broken field fails
        Assert.Equal(field, error.Key);
        Assert.Equal(new[] { expectedError }, error.Value);

        Assert.Empty(bankClient.Requests);   // rejected payments never reach the bank
    }
}

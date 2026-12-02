using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests;

public class PaymentsControllerTests
{
    private readonly Random _random = new();

    // Accepts the status as either a string or a number, so deserialising never hides
    // how it was sent; AssertStatusSentAsString checks the wire format explicitly.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    
    /// <summary>
    /// Creates a client whose outgoing bank calls still reach the simulator, but whose
    /// request bodies are recorded so tests can check what the gateway sent.
    /// </summary>
    private static HttpClient CreateClientRecordingBankRequests(List<JsonElement> bankRequests) =>
        new WebApplicationFactory<PaymentsController>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
                services.ConfigureHttpClientDefaults(http =>
                    http.AddHttpMessageHandler(() => new BankRequestRecorder(bankRequests)))))
            .CreateClient();

    private static async Task AssertStatusSentAsString(HttpResponseMessage response, string expected)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var status = json.RootElement.GetProperty("status");
        Assert.Equal(JsonValueKind.String, status.ValueKind);
        Assert.Equal(expected, status.GetString());
    }

    private sealed class BankRequestRecorder(List<JsonElement> requests) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            requests.Add(JsonDocument.Parse(body).RootElement.Clone());
            return await base.SendAsync(request, cancellationToken);
        }
    }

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

        var webApplicationFactory = new WebApplicationFactory<PaymentsController>();
        var client = webApplicationFactory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => ((ServiceCollection)services)
                .AddSingleton(paymentsRepository)))
            .CreateClient();

        // Act
        var response = await client.GetAsync($"/api/Payments/{payment.Id}");
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>(JsonOptions);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertStatusSentAsString(response, "Authorized");
        Assert.NotNull(paymentResponse);
    }

    [Fact]
    public async Task Returns404IfPaymentNotFound()
    {
        // Arrange
        var webApplicationFactory = new WebApplicationFactory<PaymentsController>();
        var client = webApplicationFactory.CreateClient();
        
        // Act
        var response = await client.GetAsync($"/api/Payments/{Guid.NewGuid()}");
        
        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PaymentAuthorisedThenRetrievedSuccessfully()
    {
        // Arrange
        var bankRequests = new List<JsonElement>();
        var client = CreateClientRecordingBankRequests(bankRequests);

        var request = new PostPaymentRequest
        {
            ExpiryYear = 2027,
            ExpiryMonth = 6,
            Amount = 1234,
            CardNumber = "1111111111111111", //ends in odd number therefore should be authorised
            Cvv = "456",
            Currency = "GBP"
        };
        
        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", request);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var bankRequest = Assert.Single(bankRequests);
        Assert.Equal("1111111111111111", bankRequest.GetProperty("card_number").GetString());
        Assert.Equal("06/2027", bankRequest.GetProperty("expiry_date").GetString());
        Assert.Equal("GBP", bankRequest.GetProperty("currency").GetString());
        Assert.Equal(1234, bankRequest.GetProperty("amount").GetInt32());
        Assert.Equal("456", bankRequest.GetProperty("cvv").GetString());

        await AssertStatusSentAsString(response, "Authorized");
        
        var result = await response.Content.ReadFromJsonAsync<PostPaymentResponse>(JsonOptions);
        Assert.Equal(PaymentStatus.Authorized, result!.Status);
        Assert.Equal(2027, result.ExpiryYear);
        Assert.Equal(6, result.ExpiryMonth);
        Assert.Equal(1234, result.Amount);
        Assert.Equal("1111", result.CardNumberLastFour);
        Assert.Equal("GBP", result.Currency);
        
        // Arrange
        var id = result.Id;

        // Act
        var getResponse = await client.GetAsync($"/api/Payments/{id}");
        var paymentResponse = await getResponse.Content.ReadFromJsonAsync<PostPaymentResponse>(JsonOptions);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        await AssertStatusSentAsString(getResponse, "Authorized");
        Assert.NotNull(paymentResponse);
        Assert.Equal(PaymentStatus.Authorized, paymentResponse!.Status);
        Assert.Equal(2027, paymentResponse.ExpiryYear);
        Assert.Equal(6, paymentResponse.ExpiryMonth);
        Assert.Equal(1234, paymentResponse.Amount);
        Assert.Equal("1111", paymentResponse.CardNumberLastFour);
        Assert.Equal("GBP", paymentResponse.Currency);
    }

    [Fact]
    public async Task PaymentDeclinedThenRetrievedSuccessfully()
    {
        // Arrange
        var bankRequests = new List<JsonElement>();
        var client = CreateClientRecordingBankRequests(bankRequests);

        var request = new PostPaymentRequest
        {
            ExpiryYear = 2028,
            ExpiryMonth = 7,
            Amount = 4321,
            CardNumber = "2222222222222222", //ends in even number therefore should be declined
            Cvv = "987",
            Currency = "EUR"
        };
        
        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", request);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var bankRequest = Assert.Single(bankRequests);
        Assert.Equal("2222222222222222", bankRequest.GetProperty("card_number").GetString());
        Assert.Equal("07/2028", bankRequest.GetProperty("expiry_date").GetString());
        Assert.Equal("EUR", bankRequest.GetProperty("currency").GetString());
        Assert.Equal(4321, bankRequest.GetProperty("amount").GetInt32());
        Assert.Equal("987", bankRequest.GetProperty("cvv").GetString());

        await AssertStatusSentAsString(response, "Declined");
        
        var result = await response.Content.ReadFromJsonAsync<PostPaymentResponse>(JsonOptions);
        Assert.Equal(PaymentStatus.Declined, result!.Status);
        Assert.Equal(2028, result.ExpiryYear);
        Assert.Equal(7, result.ExpiryMonth);
        Assert.Equal(4321, result.Amount);
        Assert.Equal("2222", result.CardNumberLastFour);
        Assert.Equal("EUR", result.Currency);
        
        // Arrange
        var id = result.Id;

        // Act
        var getResponse = await client.GetAsync($"/api/Payments/{id}");
        var paymentResponse = await getResponse.Content.ReadFromJsonAsync<PostPaymentResponse>(JsonOptions);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        await AssertStatusSentAsString(getResponse, "Declined");
        Assert.NotNull(paymentResponse);
        Assert.Equal(PaymentStatus.Declined, paymentResponse!.Status);
        Assert.Equal(2028, paymentResponse.ExpiryYear);
        Assert.Equal(7, paymentResponse.ExpiryMonth);
        Assert.Equal(4321, paymentResponse.Amount);
        Assert.Equal("2222", paymentResponse.CardNumberLastFour);
        Assert.Equal("EUR", paymentResponse.Currency);
    }
    
    [Fact]
    public async Task BankClientReturnsUnavailable()
    {
        // Arrange
        var webApplicationFactory = new WebApplicationFactory<PaymentsController>();
        var client = webApplicationFactory.CreateClient();

        var request = new PostPaymentRequest
        {
            ExpiryYear = 2029,
            ExpiryMonth = 8,
            Amount = 6789,
            CardNumber = "0000000000000000", //ends in zero therefore bank client should be unavailable
            Cvv = "123",
            Currency = "USD"
        };
        
        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", request);
        
        // Assert
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        
        var paymentResponse = await response.Content.ReadAsStringAsync();
        Assert.Empty(paymentResponse);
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
        var webApplicationFactory = new WebApplicationFactory<PaymentsController>();
        var client = webApplicationFactory.CreateClient();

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
    }
}
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Tests;

/// <summary>
/// Runs the gateway against the real bank simulator, relying on its card-number rules:
/// ending in an odd digit is authorised, even is declined, 0 is unavailable.
/// </summary>
[IntegrationTest]
public class PaymentsControllerIntegrationTests
{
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

        await PaymentJson.AssertStatusSentAsString(response, "Authorized");
        
        var result = await response.Content.ReadFromJsonAsync<PostPaymentResponse>(PaymentJson.Options);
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
        var paymentResponse = await getResponse.Content.ReadFromJsonAsync<PostPaymentResponse>(PaymentJson.Options);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        await PaymentJson.AssertStatusSentAsString(getResponse, "Authorized");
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

        await PaymentJson.AssertStatusSentAsString(response, "Declined");
        
        var result = await response.Content.ReadFromJsonAsync<PostPaymentResponse>(PaymentJson.Options);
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
        var paymentResponse = await getResponse.Content.ReadFromJsonAsync<PostPaymentResponse>(PaymentJson.Options);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        await PaymentJson.AssertStatusSentAsString(getResponse, "Declined");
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
}

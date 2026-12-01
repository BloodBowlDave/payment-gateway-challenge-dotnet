using System.Net;
using System.Net.Http.Json;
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
    
    [Fact]
    public async Task RetrievesAPaymentSuccessfully()
    {
        // Arrange
        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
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
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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
        var webApplicationFactory = new WebApplicationFactory<PaymentsController>();
        var client = webApplicationFactory.CreateClient();

        var request = new PostPaymentRequest
        {
            ExpiryYear = 2027,
            ExpiryMonth = 6,
            Amount = 1234,
            CardNumber = "1111111111111111", //ends in odd number therefore should be authorised
            Currency = "GBP"
        };
        
        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", request);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        
        var result = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();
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
        var paymentResponse = await getResponse.Content.ReadFromJsonAsync<PostPaymentResponse>();
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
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
        var webApplicationFactory = new WebApplicationFactory<PaymentsController>();
        var client = webApplicationFactory.CreateClient();

        var request = new PostPaymentRequest
        {
            ExpiryYear = 2028,
            ExpiryMonth = 7,
            Amount = 4321,
            CardNumber = "2222222222222222", //ends in even number therefore should be declined
            Currency = "EUR"
        };
        
        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", request);
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        
        var result = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();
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
        var paymentResponse = await getResponse.Content.ReadFromJsonAsync<PostPaymentResponse>();
        
        // Assert
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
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
            CardNumber = "00000000000000000000", //ends in zero therefore bank client should be unavailable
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
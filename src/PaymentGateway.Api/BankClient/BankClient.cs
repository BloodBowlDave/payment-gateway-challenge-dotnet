using System.Net;
using System.Text.Json.Serialization;

namespace PaymentGateway.Api.BankClient;

public enum BankResult { Authorized, Declined, Unavailable }

public record BankPaymentRequest(
    [property: JsonPropertyName("card_number")] string CardNumber,
    [property: JsonPropertyName("expiry_date")] string ExpiryDate, // "MM/yyyy", e.g. "04/2030"
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("amount")] int Amount,
    [property: JsonPropertyName("cvv")] string Cvv);

public record BankPaymentResponse(
    [property: JsonPropertyName("authorized")] bool Authorized,
    [property: JsonPropertyName("authorization_code")] string? AuthorizationCode);

public interface IBankClient
{
    Task<BankResult> AuthorizeAsync(BankPaymentRequest request);
}

public class BankClient(HttpClient httpClient) : IBankClient
{
    public async Task<BankResult> AuthorizeAsync(BankPaymentRequest request)
    {
        var response = await httpClient.PostAsJsonAsync("payments", request);

        switch (response.StatusCode)
        {
            case HttpStatusCode.OK:
                var body = await response.Content.ReadFromJsonAsync<BankPaymentResponse>();
                return body!.Authorized ? BankResult.Authorized : BankResult.Declined;
            case HttpStatusCode.ServiceUnavailable:
                return BankResult.Unavailable;
            default:
                throw new InvalidOperationException($"Unexpected bank response: {(int)response.StatusCode}");
        }
    }
}
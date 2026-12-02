using PaymentGateway.Api.BankClient;

namespace PaymentGateway.Api.Tests;

/// <summary>
/// Stands in for the bank: records each request and returns <see cref="Result"/>.
/// </summary>
public sealed class FakeBankClient : IBankClient
{
    public List<BankPaymentRequest> Requests { get; } = [];

    public BankResult Result { get; set; } = BankResult.Authorized;

    public Task<BankResult> AuthorizeAsync(BankPaymentRequest request)
    {
        Requests.Add(request);
        return Task.FromResult(Result);
    }
}

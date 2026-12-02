using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.BankClient;
using PaymentGateway.Api.Enums;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController(
    PaymentsRepository paymentsRepository,
    IBankClient bankClient
    ) : Controller
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PostPaymentResponse?>> GetPaymentAsync(Guid id)
    {
        var payment = paymentsRepository.Get(id);

        if (payment == null)
        {
            return NotFound();
        }

        return new OkObjectResult(payment);
    }
    
    [HttpPost]
    public async Task<ActionResult<PostPaymentResponse?>> PostPaymentAsync(PostPaymentRequest postPaymentRequest)
    {
        var bankRequest = new BankPaymentRequest(
            postPaymentRequest.CardNumber!, 
            postPaymentRequest.ExpiryMonth + '/' + postPaymentRequest.ExpiryYear.ToString(), 
            postPaymentRequest.Currency!,
            (int) postPaymentRequest.Amount!,
            postPaymentRequest.Cvv!);
        
        var bankResponse = await bankClient.AuthorizeAsync(bankRequest);

        switch (bankResponse)
        {
            case BankResult.Authorized:
            case BankResult.Declined:
                {
                    var response = new PostPaymentResponse
                    {
                        Id = Guid.NewGuid(),
                        Amount = (int) postPaymentRequest.Amount,
                        CardNumberLastFour = postPaymentRequest.CardNumber!.Substring(postPaymentRequest.CardNumber.Length - 4, 4),
                        ExpiryMonth = (int) postPaymentRequest.ExpiryMonth!,
                        Currency = postPaymentRequest.Currency!,
                        ExpiryYear = (int) postPaymentRequest.ExpiryYear!,
                        Status = bankResponse == BankResult.Authorized ? PaymentStatus.Authorized :  PaymentStatus.Declined
                    };
            
                    paymentsRepository.Add(response);
                    
                    return new OkObjectResult(response);
                }
            case BankResult.Unavailable:
                {
                    Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                    return new EmptyResult();
                }
            default:
                throw new ArgumentOutOfRangeException(nameof(bankResponse), bankResponse, null);
        }
    }
}
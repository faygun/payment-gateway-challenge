using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : Controller
{
    private readonly IPaymentRepository _paymentsRepository;
    private readonly Bank.IBankClient _bankClient;

    public PaymentsController(IPaymentRepository paymentsRepository, Bank.IBankClient bankClient)
    {
        _paymentsRepository = paymentsRepository;
        _bankClient = bankClient;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentResponse?>> GetPaymentAsync(Guid id)
    {
        var payment = await _paymentsRepository.GetByIdAsync(id);

        return new OkObjectResult(payment);
    }

    [HttpPost]
    public async Task<ActionResult<PaymentResponse>> PaymentAsync(PostPaymentRequest request)
    {
        var result = await _bankClient.ProcessPaymentAsync(new Bank.Models.BankPaymentRequest());
        return new OkObjectResult(new PaymentResponse());
    }
}
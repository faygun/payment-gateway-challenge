using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentResponse>> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var payment = await _paymentService.GetPaymentAsync(id, cancellationToken);

        return payment is null ? NotFound() : Ok(payment);
    }

    [HttpGet]
    public async Task<ActionResult<List<PaymentResponse>>> GetPaymentsAsync(CancellationToken cancellationToken = default)
    {
        var payments = await _paymentService.GetPaymentsAsync(cancellationToken);

        return payments is null ? NotFound() : Ok(payments);
    }

    [HttpPost]
    public async Task<ActionResult<PaymentResponse>> PaymentAsync(PostPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var result = await _paymentService.ProcessPaymentAsync(request, cancellationToken);
        return new OkObjectResult(result);
    }
}
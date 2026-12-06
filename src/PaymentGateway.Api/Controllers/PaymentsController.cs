using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : Controller
{
    private readonly PaymentRepository _paymentsRepository;

    public PaymentsController(PaymentRepository paymentsRepository)
    {
        _paymentsRepository = paymentsRepository;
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
        return new OkObjectResult(new PaymentResponse());
    }
}
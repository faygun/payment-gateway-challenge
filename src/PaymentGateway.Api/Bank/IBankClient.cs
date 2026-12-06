using PaymentGateway.Api.Bank.Models;

namespace PaymentGateway.Api.Bank
{
    public interface IBankClient
    {
        Task<BankPaymentResponse> ProcessPaymentAsync(BankPaymentRequest request, CancellationToken cancellationToken = default);
    }
}

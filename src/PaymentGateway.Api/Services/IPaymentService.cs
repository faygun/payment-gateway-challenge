using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Services
{
    public interface IPaymentService
    {
        Task<PaymentResponse> ProcessPaymentAsync(PostPaymentRequest request, CancellationToken cancellationToken = default);
        Task<List<PaymentResponse>> GetPaymentsAsync(CancellationToken cancellationToken = default);
        Task<PaymentResponse?> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default);
    }
}

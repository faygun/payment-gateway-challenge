using PaymentGateway.Api.Models.Domain;

namespace PaymentGateway.Api.Services
{
    public interface IPaymentRepository
    {
        Task AddAsync(Payment payment, CancellationToken cancellationToken = default);
        Task<List<Payment>> GetAllAsync(CancellationToken cancellationToken = default);
        Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    }
}

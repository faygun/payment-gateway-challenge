
using System.Collections.Concurrent;
using PaymentGateway.Api.Models.Domain;
namespace PaymentGateway.Api.Services;

public class PaymentRepository : IPaymentRepository
{
    private readonly ConcurrentDictionary<Guid, Payment> _payments = new();
    
    public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_payments.TryAdd(payment.Id, payment))
        {
            throw new InvalidOperationException($"Payment with ID {payment.Id} already exists.");
        }

        return Task.CompletedTask;
    }

    public Task<List<Payment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var payments = _payments.Values.ToList();
        
        return Task.FromResult(payments);
    }

    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _payments.TryGetValue(id, out var payment);

        return Task.FromResult(payment);
    }
}

using System.Collections.Concurrent;

using PaymentGateway.Api.Models.Domain;
using PaymentGateway.Api.Models.Responses;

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

    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _payments.TryGetValue(id, out var payment);

        return Task.FromResult(payment);
    }
}
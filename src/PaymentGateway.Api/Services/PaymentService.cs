
using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Bank.Models;
using PaymentGateway.Api.Exceptions;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Domain;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Validation;

namespace PaymentGateway.Api.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly IPaymentRepository _paymentRepository;
        private readonly IBankClient _bankClient;
        private readonly PaymentRequestValidator _validator;
        private readonly TimeProvider _timeProvider;
        public PaymentService(IPaymentRepository paymentRepository, IBankClient bankClient, PaymentRequestValidator validator, TimeProvider timeProvider)
        {
            _paymentRepository = paymentRepository;
            _bankClient = bankClient;
            _validator = validator;
            _timeProvider = timeProvider;
        }
        public async Task<PaymentResponse> ProcessPaymentAsync(PostPaymentRequest request, CancellationToken cancellationToken = default)
        {
            var errors =_validator.Validate(request);
            if(errors.Count > 0)
            {
                throw new PaymentValidationException(errors);
            }

            var currency = request.Currency.ToUpperInvariant();
            // call bank api...
            var result = await _bankClient.ProcessPaymentAsync(new BankPaymentRequest{
                Amount = request.Amount,
                Currency = currency,
                CardNumber = request.CardNumber,
                Cvv = request.Cvv,
                ExpiryDate = FormattableString.Invariant($"{request.ExpiryMonth:D2}/{request.ExpiryYear:D4}")
            }, cancellationToken);

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                Amount = request.Amount,
                Currency = currency,
                CardNumberLastFour = request.CardNumber[^4..],
                ExpiryMonth = request.ExpiryMonth,
                ExpiryYear = request.ExpiryYear,
                AuthorizationCode = result.AuthorizationCode,
                Status = result.Authorized == true
                    ? PaymentStatus.Authorized
                    : PaymentStatus.Declined,
                CreatedAtUTC = _timeProvider.GetUtcNow()
            };
            
            // save it in database...
            await _paymentRepository.AddAsync(payment, CancellationToken.None);


            return MapToResponse(payment);
        }

        public async Task<PaymentResponse?> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var payment = await _paymentRepository.GetByIdAsync(id, cancellationToken);

            return payment is null ? null : MapToResponse(payment);
        }

        private static PaymentResponse MapToResponse(Payment payment)
        {
            return new PaymentResponse
            {
                Amount = payment.Amount,
                CardNumberLastFour = payment.CardNumberLastFour,
                Currency = payment.Currency,
                ExpiryMonth = payment.ExpiryMonth,
                ExpiryYear = payment.ExpiryYear,
                Status = payment.Status,
                Id = payment.Id
            };
        }
    }
}

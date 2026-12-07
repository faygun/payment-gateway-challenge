

using System.Diagnostics;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Bank.Models;
using PaymentGateway.Api.Exceptions;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Domain;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Observability;
using PaymentGateway.Api.Validation;

namespace PaymentGateway.Api.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly IPaymentRepository _paymentRepository;
        private readonly IBankClient _bankClient;
        private readonly PaymentRequestValidator _validator;
        private readonly TimeProvider _timeProvider;
        private readonly ILogger<PaymentService> _logger;
        private readonly PaymentMetrics _metrics;
        public PaymentService(IPaymentRepository paymentRepository, IBankClient bankClient, PaymentRequestValidator validator, TimeProvider timeProvider, ILogger<PaymentService> logger, PaymentMetrics metrics)
        {
            _paymentRepository = paymentRepository;
            _bankClient = bankClient;
            _validator = validator;
            _timeProvider = timeProvider;
            _logger = logger;
            _metrics = metrics;
        }
        public async Task<PaymentResponse> ProcessPaymentAsync(PostPaymentRequest request, CancellationToken cancellationToken = default)
        {
            using var activity = PaymentTracing.Source.StartActivity("ProcessPayment");

            var errors =_validator.Validate(request);
            if(errors.Count > 0)
            {
                // set tags for tracing...
                activity?.SetTag("payment.status", "Rejected");
                activity?.SetTag("payment.validation.error_count", errors.Count);

                // collect reject metric here...
                _metrics.RecordPaymentAttempt(PaymentStatus.Rejected.ToString());

                _logger.LogInformation("Payment request is rejected. Invalid field(s) : {invalidFields}", string.Join(',', errors.Keys));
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

            _logger.LogInformation("Payment {paymentID} processed with the status {paymentStatus}.", payment.Id, payment.Status.ToString());
            
            // collect payment status metrics here...
            _metrics.RecordPaymentAttempt(payment.Status.ToString());

            // set tags for tracing...
            activity?.SetTag("payment.status", payment.Status.ToString());
            activity?.SetTag("payment.id", payment.Id.ToString());
            activity?.SetStatus(ActivityStatusCode.Ok);

            return MapToResponse(payment);
        }

        public async Task<PaymentResponse?> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var payment = await _paymentRepository.GetByIdAsync(id, cancellationToken);

            return payment is null ? null : MapToResponse(payment);
        }

        public async Task<List<PaymentResponse>> GetPaymentsAsync(CancellationToken cancellationToken = default)
        {
            var payments = await _paymentRepository.GetAllAsync(cancellationToken);

            return payments.Select(x => MapToResponse(x)).ToList();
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

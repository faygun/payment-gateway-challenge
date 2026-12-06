using PaymentGateway.Api.Models.Requests;

namespace PaymentGateway.Api.Validation
{
    public class PaymentRequestValidator
    {
        // it is helpful for testing, the time can be mocked in unit tests to simulate different scenarios...
        private readonly TimeProvider _timeProvider;
        private static readonly HashSet<string> SupportedCurrencies = new(StringComparer.OrdinalIgnoreCase)
        {
            "GBP",
            "USD",
            "EUR"
        };

        public PaymentRequestValidator(TimeProvider timeProvider)
        {
            _timeProvider = timeProvider;   
        }

        public Dictionary<string, string[]> Validate(PostPaymentRequest request)
        {
            var result = new Dictionary<string, string[]>();
            
            ValidateCardNumber(request.CardNumber, result);

            ValidateExpiryDate(request.ExpiryMonth, request.ExpiryYear, result);
            
            ValidateCurrency(request.Currency, result);
            
            ValidateAmount(request.Amount, result);
            
            ValidateCvv(request.Cvv, result);

            return result;
        }
        private static void ValidateCardNumber(string? cardNumber, Dictionary<string, string[]> result)
        {
            if (string.IsNullOrWhiteSpace(cardNumber))
            {
                result.Add(nameof(PostPaymentRequest.CardNumber), new[] { "Card number is required." });
            }
            else if (cardNumber.Length < 14 || cardNumber.Length > 19)
            {
                result.Add(nameof(PostPaymentRequest.CardNumber), new[] { "Card number must be between 14 and 19 digits." });
            }
            else if (!cardNumber.All(char.IsAsciiDigit))
            {
                result.Add(nameof(PostPaymentRequest.CardNumber), new[] { "Card number must contain only digits." });
            }
        }

        private void ValidateExpiryDate(int expiryMonth, int expiryYear, Dictionary<string, string[]> result)
        {
            var now = _timeProvider.GetUtcNow();
            if (expiryMonth < 1 || expiryMonth > 12)
            {
                result.Add(nameof(PostPaymentRequest.ExpiryMonth), new[] { "Expiry month must be between 1 and 12." });
            }
            else if (expiryYear < now.Year || expiryYear > 9999)
            {
                result.Add(nameof(PostPaymentRequest.ExpiryYear), new[] { "Expiry year is invalid." });
            }
            else if(expiryYear == now.Year && expiryMonth < now.Month)
            {
                result.Add(nameof(PostPaymentRequest.ExpiryMonth), new[] { "Card has expired." });
            }
        }

        private static void ValidateCurrency(string? currency, Dictionary<string, string[]> result)
        {
            if (string.IsNullOrWhiteSpace(currency))
            {
                result.Add(nameof(PostPaymentRequest.Currency), new[] { "Currency is required." });
            }
            else if (!SupportedCurrencies.Contains(currency))
            {
                result.Add(nameof(PostPaymentRequest.Currency), new[] { $"Supported currencies: {string.Join(", ", SupportedCurrencies)}." });
            }
        }

        private static void ValidateAmount(int amount, Dictionary<string, string[]> result)
        {
            if (amount <= 0)
            {
                result.Add(nameof(PostPaymentRequest.Amount), new[] { "Amount must be greater than zero." });
            }
        }

        private static void ValidateCvv(string? cvv, Dictionary<string, string[]> result)
        {
            if (string.IsNullOrWhiteSpace(cvv))
            {
                result.Add(nameof(PostPaymentRequest.Cvv), new[] { "CVV is required." });
            }
            else if (cvv.Length < 3 || cvv.Length > 4)
            {
                result.Add(nameof(PostPaymentRequest.Cvv), new[] { "CVV must be between 3 and 4 digits." });
            }
            else if (!cvv.All(char.IsAsciiDigit))
            {
                result.Add(nameof(PostPaymentRequest.Cvv), new[] { "CVV must contain only digits." });
            }
        }
    }
}

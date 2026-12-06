namespace PaymentGateway.Api.Exceptions
{
    public class PaymentValidationException : Exception
    {
        public Dictionary<string, string[]> Errors { get; }

        public PaymentValidationException(
            Dictionary<string, string[]> errors)
            : base("Payment request validation failed.")
        {
            Errors = errors;
        }
    }
}

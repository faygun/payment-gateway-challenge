namespace PaymentGateway.Api.Bank.Exceptions
{
    public class InvalidBankResponseException : Exception
    {
        public InvalidBankResponseException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
            
        }
    }
}

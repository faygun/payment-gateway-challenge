namespace PaymentGateway.Api.Bank
{
    public class BankOptions
    {
        public const string SectionName = "BankApi";
        public string BaseUrl { get; set; } = string.Empty;
        public int TimeoutInSeconds { get; set; }
    }
}

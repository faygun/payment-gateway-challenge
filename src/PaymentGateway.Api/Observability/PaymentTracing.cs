using System.Diagnostics;

namespace PaymentGateway.Api.Observability
{
    public class PaymentTracing
    {
        public static readonly ActivitySource Source = new("PaymentGateway");
    }
}
